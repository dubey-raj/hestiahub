using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Payments;
using SmartSociety.Application.Stores;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Payments;
using SmartSociety.Domain.Societies;
using SmartSocietynet48.Infrastructure.Persistence;
using SmartSocietynet48.Infrastructure.Reports;

namespace SmartSocietynet48.Infrastructure.Payments
{
    public sealed class PaymentStore :
        IPaymentStore, IPaymentService, IAdvanceAllocator
    {
        private readonly DatabaseScope _database;
        private readonly SmartSociety.Application.Auditing.IAuditWriter _audit;
        private readonly IClock _clock;
        private readonly PaymentWorkflows _workflows;
        private readonly IPenaltyCalculator _penalties;
        private readonly IInvoicePaymentRequestService _paymentRequests;

        public PaymentStore(
            DatabaseScope database,
            SmartSociety.Application.Auditing.IAuditWriter audit,
            IClock clock,
            PaymentWorkflows workflows,
            IPenaltyCalculator penalties,
            IInvoicePaymentRequestService paymentRequests)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _audit = audit ?? throw new ArgumentNullException(nameof(audit));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _workflows = workflows ?? throw new ArgumentNullException(nameof(workflows));
            _penalties = penalties ?? throw new ArgumentNullException(nameof(penalties));
            _paymentRequests = paymentRequests ??
                throw new ArgumentNullException(nameof(paymentRequests));
        }

        public async Task<Payment> FindPaymentAsync(
            Guid societyId, Guid paymentId, CancellationToken cancellationToken)
        {
            var row = await LoadPaymentRowAsync(
                societyId, paymentId, cancellationToken);
            return ToPayment(row);
        }

        public async Task<IReadOnlyList<PaymentAllocation>> ListAllocationsAsync(
            Guid societyId, Guid paymentId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<AllocationRow>(
                @"SELECT ""Id"", ""SocietyId"", ""FlatId"", ""PaymentId"",
                         ""InvoiceId"", ""InvoiceLineId"", ""LineAmount"", ""TaxAmount"",
                         ""Amount"", ""Source"", ""CreatedAt""
                  FROM ""PaymentAllocations""
                  WHERE ""SocietyId"" = @SocietyId AND ""PaymentId"" = @PaymentId
                  ORDER BY ""CreatedAt"", ""Id""",
                new { SocietyId = societyId, PaymentId = paymentId },
                cancellationToken);
            return rows.Select(ToAllocation).ToList();
        }

        public async Task<decimal> GetAdvanceBalanceAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            return await _database.ExecuteScalarAsync<decimal?>(
                @"SELECT ""Amount"" FROM ""AdvanceBalances""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId",
                new { SocietyId = societyId, FlatId = flatId },
                cancellationToken) ?? 0m;
        }

        public async Task AddPaymentAsync(
            Payment payment, IReadOnlyList<PaymentAllocation> allocations,
            CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                @"INSERT INTO ""Payments""
                  (""Id"", ""SocietyId"", ""FlatId"", ""PaymentDate"", ""Amount"",
                   ""Currency"", ""Mode"", ""PayerReference"", ""ExternalReference"",
                   ""Status"", ""CreatedAt"", ""CreatedBy"")
                  VALUES (@Id, @SocietyId, @FlatId, @PaymentDate, @Amount,
                          @Currency, @Mode, @PayerReference, @ExternalReference,
                          @Status, @CreatedAt, @CreatedBy)",
                new
                {
                    payment.Id,
                    payment.SocietyId,
                    payment.FlatId,
                    payment.PaymentDate,
                    payment.Amount,
                    payment.Currency,
                    payment.Mode,
                    payment.PayerReference,
                    payment.ExternalReference,
                    Status = payment.Status.ToString(),
                    payment.CreatedAt,
                    CreatedBy = Guid.Parse(payment.CreatedBy)
                }, cancellationToken);
            foreach (var allocation in allocations)
                await InsertAllocationAsync(allocation, cancellationToken);
        }

        public async Task AddAdjustmentAsync(
            FinancialAdjustment adjustment,
            IReadOnlyList<FinancialAdjustmentAllocation> allocations,
            CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                @"INSERT INTO ""FinancialAdjustments""
                  (""Id"", ""SocietyId"", ""FlatId"", ""OriginalPaymentId"",
                   ""ReplacementPaymentId"", ""Reason"", ""OriginalSnapshot"",
                   ""CorrectionSnapshot"", ""CreatedAt"", ""CreatedBy"")
                  VALUES (@Id, @SocietyId, @FlatId, @OriginalPaymentId,
                          @ReplacementPaymentId, @Reason, @OriginalSnapshot,
                          @CorrectionSnapshot, @CreatedAt, @CreatedBy)",
                new
                {
                    adjustment.Id,
                    adjustment.SocietyId,
                    adjustment.FlatId,
                    adjustment.OriginalPaymentId,
                    adjustment.ReplacementPaymentId,
                    adjustment.Reason,
                    adjustment.OriginalSnapshot,
                    adjustment.CorrectionSnapshot,
                    adjustment.CreatedAt,
                    CreatedBy = Guid.Parse(adjustment.CreatedBy)
                }, cancellationToken);
            foreach (var allocation in allocations)
                await ExecuteAsync(
                    @"INSERT INTO ""FinancialAdjustmentAllocations""
                      (""Id"", ""SocietyId"", ""FinancialAdjustmentId"",
                       ""OriginalAllocationId"", ""InvoiceId"", ""InvoiceLineId"",
                       ""LineAmount"", ""TaxAmount"", ""Amount"", ""CreatedAt"")
                      VALUES (@Id, @SocietyId, @FinancialAdjustmentId,
                              @OriginalAllocationId, @InvoiceId, @InvoiceLineId,
                              @LineAmount, @TaxAmount, @Amount, @CreatedAt)",
                    allocation, cancellationToken);
        }

        public async Task<PaymentRecord> RecordAsync(
            string actorId, string traceId, Guid societyId, CreatePayment request,
            CancellationToken cancellationToken)
        {
            return await RecordCoreAsync(
                actorId, traceId, societyId, request, null, true,
                cancellationToken);
        }

        private async Task<PaymentRecord> RecordCoreAsync(
            string actorId, string traceId, Guid societyId, CreatePayment request,
            Guid? targetInvoiceId, bool stagePaymentAudit,
            CancellationToken cancellationToken)
        {
            request = _workflows.ValidatePayment(request);
            await RequireFlatAsync(societyId, request.FlatId, cancellationToken);
            await _database.AcquireFinancialLockAsync(
                FinancialLockResource.Flat(request.FlatId), cancellationToken);
            if (!string.IsNullOrWhiteSpace(request.ExternalReference) &&
                (await LockExternalReferenceAsync(
                    societyId, request.ExternalReference.Trim(), cancellationToken)) &&
                await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""Payments""
                      WHERE ""SocietyId"" = @SocietyId
                        AND ""ExternalReference"" = @ExternalReference
                        AND DATALENGTH(""ExternalReference"") = DATALENGTH(@ExternalReference)
                        AND ""Status"" = 'Recorded'",
                    new
                    {
                        SocietyId = societyId,
                        ExternalReference = request.ExternalReference.Trim()
                    },
                    cancellationToken) != 0)
                throw new DuplicatePaymentReferenceException(
                    "The external payment reference is already recorded in this society.");
            if (!string.IsNullOrWhiteSpace(request.ExternalReference))
                request = new CreatePayment(
                    request.FlatId, request.Amount, request.PaymentDate,
                    request.Mode, request.PayerReference,
                    request.ExternalReference.Trim());
            await ApplyAvailableAdvanceAsync(
                societyId, request.FlatId, actorId, null, cancellationToken);

            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                SocietyId = societyId,
                FlatId = request.FlatId,
                PaymentDate = request.PaymentDate,
                Amount = request.Amount,
                Currency = "INR",
                Mode = request.Mode,
                PayerReference = request.PayerReference,
                ExternalReference = request.ExternalReference,
                Status = PaymentStatus.Recorded,
                CreatedAt = _clock.UtcNow,
                CreatedBy = actorId
            };
            var allocations = await AllocateAsync(
                payment, PaymentAllocationSource.Payment, targetInvoiceId,
                cancellationToken);
            await AddPaymentAsync(payment, allocations, cancellationToken);
            await UpdateInvoiceStatusesAsync(
                societyId, allocations.Select(item => item.InvoiceId).Distinct(),
                cancellationToken);
            var allocated = allocations.Sum(item => item.Amount);
            var advance = request.Amount - allocated;
            if (advance > 0)
                await AddAdvanceAsync(
                    actorId, societyId, request.FlatId, payment.Id,
                    advance, AdvanceMovementKind.Credit, cancellationToken);
            if (stagePaymentAudit)
                StageAudit(actorId, traceId, "Record", "Payment",
                    societyId, payment.Id);
            return await ToPaymentRecordAsync(
                societyId, payment.Id, cancellationToken);
        }

        public async Task<UpiPaymentReconciliationRecord> ReconcileUpiAsync(
            string actorId, string traceId, Guid societyId,
            CreateUpiPaymentReconciliation request,
            CancellationToken cancellationToken)
        {
            _workflows.ValidateUpiReconciliation(request);
            var reference = await _paymentRequests.GetByReferenceAsync(
                societyId, request.RequestReference.Trim(), cancellationToken);
            if (reference == null || !reference.IsCurrent)
                throw new PaymentValidationException(
                    "The UPI payment request is not current.");
            await _database.AcquireFinancialLockAsync(
                FinancialLockResource.Flat(reference.FlatId), cancellationToken);
            await _database.AcquireFinancialLockAsync(
                FinancialLockResource.PaymentRequest(societyId, reference.InvoiceId), cancellationToken);
            reference = await _paymentRequests.GetByReferenceAsync(
                societyId, request.RequestReference.Trim(), cancellationToken);
            if (reference == null || !reference.IsCurrent)
                throw new PaymentValidationException("The UPI payment request is not current.");
            var referenceAmount = decimal.Parse(
                reference.Amount, NumberStyles.Number, CultureInfo.InvariantCulture);
            if (request.Amount != referenceAmount)
                throw new PaymentValidationException(
                    "The reconciled amount does not match the UPI request.");
            var payment = await RecordCoreAsync(
                actorId, traceId, societyId,
                new CreatePayment(
                    reference.FlatId,
                    request.Amount,
                    request.StatementDate,
                    "UPI",
                    reference.Reference,
                    request.BankTransactionId.Trim()),
                reference.InvoiceId, false,
                cancellationToken);
            var consumed = await _database.ExecuteAsync(
                @"UPDATE ""InvoicePaymentRequests""
                  SET ""IsCurrent"" = 0, ""SupersededAt"" = @SupersededAt
                  WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId
                    AND ""IsCurrent"" = 1",
                new
                {
                    Id = reference.RequestId,
                    SocietyId = societyId,
                    SupersededAt = _clock.UtcNow
                }, cancellationToken);
            if (consumed != 1)
                throw new PaymentValidationException(
                    "The UPI payment request is no longer current.");
            await ApplyAvailableAdvanceAsync(
                societyId, reference.FlatId, actorId, null, cancellationToken);
            StageAudit(actorId, traceId, "ReconcileUPI", "Payment",
                societyId, payment.Id);
            payment = await ToPaymentRecordAsync(
                societyId, payment.Id, cancellationToken);
            var invoiceOutstanding = await InvoiceOutstandingAsync(
                societyId, reference.InvoiceId, cancellationToken);
            return new UpiPaymentReconciliationRecord(
                payment.Id, reference.InvoiceId, reference.Reference,
                request.BankTransactionId, payment.Amount,
                Money(invoiceOutstanding),
                payment.Advance, actorId);
        }

        public async Task<PaymentPage> ListAsync(
            string userId, IReadOnlyList<string> roles, Guid societyId,
            int page, int pageSize, CancellationToken cancellationToken)
        {
            _workflows.ValidatePage(page, pageSize);
            var privileged = _workflows.IsPrivileged(roles);
            var offset = _workflows.CheckedOffset(page, pageSize);
            var where = @"p.""SocietyId"" = @SocietyId";
            if (!privileged)
                where += @" AND EXISTS (
                    SELECT 1 FROM ""Ownerships"" o
                    JOIN ""Residents"" r ON r.""Id"" = o.""ResidentId""
                      AND r.""SocietyId"" = o.""SocietyId""
                    WHERE o.""SocietyId"" = p.""SocietyId""
                      AND o.""FlatId"" = p.""FlatId""
                      AND r.""UserId"" = @UserId
                      AND r.""Status"" = 'Active'
                      AND o.""EffectiveFrom"" <= p.""PaymentDate""
                      AND (o.""EffectiveUntil"" IS NULL
                           OR o.""EffectiveUntil"" >= p.""PaymentDate"" ))";
            var rows = await _database.QueryAsync<PaymentRow>(
                @"SELECT p.""Id"", p.""SocietyId"", p.""FlatId"", f.""Identifier"" AS ""FlatIdentifier"",
                         p.""PaymentDate"", p.""Amount"", p.""Currency"", p.""Mode"",
                         p.""PayerReference"", p.""ExternalReference"", p.""Status"",
                         p.""CreatedAt"", LOWER(CONVERT(nvarchar(36), p.""CreatedBy"")) AS ""CreatedBy"", p.""ReversedAt""
                  FROM ""Payments"" p
                  JOIN ""Flats"" f ON f.""Id"" = p.""FlatId"" AND f.""SocietyId"" = p.""SocietyId""
                  WHERE " + where + @"
                  ORDER BY p.""PaymentDate"" DESC, p.""CreatedAt"" DESC, p.""Id""
                  OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new
                {
                    SocietyId = societyId,
                    UserId = Guid.Parse(userId),
                    Offset = offset,
                    PageSize = pageSize
                }, cancellationToken);
            var items = new List<PaymentHistoryRecord>();
            foreach (var row in rows)
            {
                var record = await ToPaymentRecordAsync(
                    societyId, row.Id, cancellationToken);
                items.Add(new PaymentHistoryRecord(
                    row.Id, row.FlatId, row.FlatIdentifier,
                    CivilDate.FromDateTime(row.PaymentDate).ToString(),
                    record.Amount, record.Advance, row.Mode, row.PayerReference,
                    row.ExternalReference, record.PenaltySettled, record.Allocations,
                    record.ResultingBalance, row.Currency));
            }
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Payments"" p WHERE " + where,
                new { SocietyId = societyId, UserId = Guid.Parse(userId) }, cancellationToken);
            return new PaymentPage(items, page, pageSize, total);
        }

        public async Task<FlatBalanceRecord> GetBalanceAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            var flat = await _database.QuerySingleOrDefaultAsync<FlatBalanceRow>(
                @"SELECT f.""Id"" AS ""FlatId"", f.""Identifier"" AS ""FlatIdentifier"",
                         COALESCE(SUM(i.""Total""), 0) AS ""OriginalInvoiced""
                  FROM ""Flats"" f
                  LEFT JOIN ""Invoices"" i ON i.""FlatId"" = f.""Id""
                    AND i.""SocietyId"" = f.""SocietyId""
                    AND i.""Status"" <> 'Cancelled'
                  WHERE f.""SocietyId"" = @SocietyId AND f.""Id"" = @FlatId
                  GROUP BY f.""Id"", f.""Identifier""",
                new { SocietyId = societyId, FlatId = flatId },
                cancellationToken);
            if (flat == null)
                return null;
            var invoiceIds = await _database.QueryAsync<Guid>(
                @"SELECT ""Id"" FROM ""Invoices""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                    AND ""Status"" <> 'Cancelled'",
                new { SocietyId = societyId, FlatId = flatId }, cancellationToken);
            decimal penalty = 0;
            foreach (var invoiceId in invoiceIds)
            {
                var projection = await _penalties.ProjectAsync(
                    societyId, invoiceId, _clock.IndiaToday(), cancellationToken);
                penalty += projection.Due;
            }
            var allocated = await _database.ExecuteScalarAsync<decimal?>(
                @"SELECT
                    COALESCE((SELECT SUM(""Amount"") FROM ""PaymentAllocations""
                              WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId), 0) +
                    COALESCE((SELECT SUM(r.""Amount"")
                              FROM ""FinancialAdjustmentAllocations"" r
                              JOIN ""FinancialAdjustments"" f
                                ON f.""Id"" = r.""FinancialAdjustmentId""
                              WHERE f.""SocietyId"" = @SocietyId
                                AND f.""FlatId"" = @FlatId), 0)",
                new { SocietyId = societyId, FlatId = flatId },
                cancellationToken) ?? 0m;
            var originalOutstanding = Math.Max(0, flat.OriginalInvoiced - allocated);
            var advance = await GetAdvanceBalanceAsync(
                societyId, flatId, cancellationToken);
            return new FlatBalanceRecord(
                flatId, flat.FlatIdentifier, Money(originalOutstanding),
                Money(penalty), Money(0), Money(originalOutstanding + penalty),
                Money(advance));
        }

        public async Task<PaymentReceiptDetail> GetReceiptDetailAsync(
            Guid societyId, Guid paymentId, CancellationToken cancellationToken)
        {
            var row = await LoadPaymentRowAsync(
                societyId, paymentId, cancellationToken);
            if (row == null)
                return null;
            var context = await _database.QuerySingleAsync<ReceiptContextRow>(
                @"SELECT s.""Name"" AS ""SocietyName"", s.""Address"" AS ""SocietyAddress"",
                         f.""Identifier"" AS ""FlatIdentifier""
                  FROM ""Payments"" p
                  JOIN ""Societies"" s ON s.""Id"" = p.""SocietyId""
                  JOIN ""Flats"" f ON f.""Id"" = p.""FlatId""
                    AND f.""SocietyId"" = p.""SocietyId""
                  WHERE p.""Id"" = @PaymentId AND p.""SocietyId"" = @SocietyId",
                new { PaymentId = paymentId, SocietyId = societyId },
                cancellationToken);
            var owners = await _database.QueryAsync<string>(
                @"SELECT r.""FullName""
                  FROM ""Ownerships"" o
                  JOIN ""Residents"" r ON r.""Id"" = o.""ResidentId""
                    AND r.""SocietyId"" = o.""SocietyId""
                  WHERE o.""SocietyId"" = @SocietyId AND o.""FlatId"" = @FlatId
                    AND o.""EffectiveFrom"" <= @PaymentDate
                    AND (o.""EffectiveUntil"" IS NULL OR o.""EffectiveUntil"" >= @PaymentDate)
                  ORDER BY r.""FullName""",
                new
                {
                    SocietyId = societyId,
                    row.FlatId,
                    PaymentDate = row.PaymentDate
                }, cancellationToken);
            var allocations = await _database.QueryAsync<ReceiptAllocationRow>(
                @"SELECT a.""InvoiceId"", LOWER(CONVERT(nvarchar(36), i.""Id"")) AS ""BillNo"",
                         a.""LineAmount"" + a.""TaxAmount"" AS ""Amount"",
                         COALESCE(pen.""Amount"" + pen.""TaxAmount"", 0) AS ""PenaltySettled""
                  FROM ""PaymentAllocations"" a
                  JOIN ""Invoices"" i ON i.""Id"" = a.""InvoiceId""
                  LEFT JOIN ""PenaltySettlements"" pen ON pen.""InvoiceId"" = a.""InvoiceId""
                    AND pen.""PaymentId"" = a.""PaymentId"" AND pen.""ReversedAt"" IS NULL
                  WHERE a.""PaymentId"" = @PaymentId AND a.""SocietyId"" = @SocietyId
                  ORDER BY i.""IssueDate"", i.""Id"", a.""Id""",
                new { PaymentId = paymentId, SocietyId = societyId },
                cancellationToken);
            var record = await ToPaymentRecordAsync(
                societyId, paymentId, cancellationToken);
            return new PaymentReceiptDetail(
                row.Id, row.FlatId, context.SocietyName, context.SocietyAddress,
                context.FlatIdentifier, owners,
                CivilDate.FromDateTime(row.PaymentDate).ToString(),
                Money(row.Amount), AmountInWords(row.Amount), row.Mode,
                row.PayerReference, row.ExternalReference, record.Advance,
                record.PenaltySettled, record.ResultingBalance,
                allocations.Select(item => new PaymentReceiptAllocationRecord(
                    item.InvoiceId, item.BillNo, Money(item.Amount),
                    Money(item.PenaltySettled))).ToList(),
                row.Currency);
        }

        public async Task<byte[]> GetReceiptAsync(
            Guid societyId, Guid paymentId, CancellationToken cancellationToken)
        {
            var details = await GetReceiptDetailAsync(
                societyId, paymentId, cancellationToken);
            if (details == null)
                return null;
            return SimplePdfSerializer.Create(
                "Payment Receipt " + details.Id.ToString("D"),
                new[]
                {
                    details.SocietyName,
                    "Flat " + details.FlatIdentifier,
                    "Date " + details.Date,
                    "Amount INR " + details.Amount,
                    "Mode " + details.Mode,
                    "Reference " + details.PayerReference,
                    details.AmountInWords
                }.Concat(details.Allocations.Select(item =>
                    "Invoice " + item.BillNo + " INR " + item.Amount)));
        }

        public async Task<FinancialAdjustmentRecord> AdjustAsync(
            string actorId, string traceId, Guid societyId,
            CreateFinancialAdjustment request, CancellationToken cancellationToken)
        {
            _workflows.ValidateAdjustment(request);
            var original = await LoadPaymentRowAsync(
                societyId, request.OriginalPaymentId, cancellationToken);
            if (original == null || original.Status != "Recorded")
                throw new PaymentValidationException(
                    "The original payment is not eligible for adjustment.");
            await _database.AcquireFinancialLockAsync(
                FinancialLockResource.Flat(original.FlatId), cancellationToken);
            original = await LoadPaymentRowAsync(
                societyId, request.OriginalPaymentId, cancellationToken);
            if (original == null || original.Status != "Recorded")
                throw new PaymentValidationException(
                    "The original payment is not eligible for adjustment.");
            if (await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""FinancialAdjustments""
                      WHERE ""SocietyId"" = @SocietyId
                        AND ""OriginalPaymentId"" = @OriginalPaymentId",
                    new
                    {
                        SocietyId = societyId,
                        request.OriginalPaymentId
                    }, cancellationToken) != 0)
                throw new PaymentValidationException(
                    "A financial adjustment already exists for this payment.");

            var originalRecord = await ToPaymentRecordAsync(
                societyId, original.Id, cancellationToken);
            var originalSnapshot = SnapshotFromRecord(original, originalRecord);
            Guid? replacementId = null;
            FinancialPaymentSnapshot correction = null;
            var reversals = await ListAllocationsAsync(
                societyId, original.Id, cancellationToken);
            await _database.ExecuteAsync(
                @"UPDATE ""Payments"" SET ""Status"" = 'Reversed', ""ReversedAt"" = @ReversedAt
                  WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId",
                new { Id = original.Id, SocietyId = societyId, ReversedAt = _clock.UtcNow },
                cancellationToken);
            await _penalties.ReverseSettlementAsync(
                societyId, original.Id, cancellationToken);
            if (originalRecord.Advance != "0.00")
                await AddAdvanceAsync(
                    actorId, societyId, original.FlatId, original.Id,
                    -decimal.Parse(
                        originalRecord.Advance, NumberStyles.Number,
                        CultureInfo.InvariantCulture),
                    AdvanceMovementKind.Reversal, cancellationToken);

            if (request.Replacement != null)
            {
                var replacementRequest = _workflows.ParseReplacement(
                    request.Replacement, original.FlatId);
                var replacementRecord = await RecordAsync(
                    actorId, traceId, societyId, replacementRequest,
                    cancellationToken);
                replacementId = replacementRecord.Id;
                var replacementRow = await LoadPaymentRowAsync(
                    societyId, replacementRecord.Id, cancellationToken);
                correction = SnapshotFromRecord(replacementRow, replacementRecord);
            }
            var adjustment = new FinancialAdjustment
            {
                Id = Guid.NewGuid(),
                SocietyId = societyId,
                FlatId = original.FlatId,
                OriginalPaymentId = original.Id,
                ReplacementPaymentId = replacementId,
                Reason = request.Reason,
                OriginalSnapshot = JsonConvert.SerializeObject(originalSnapshot),
                CorrectionSnapshot = JsonConvert.SerializeObject(correction),
                CreatedAt = _clock.UtcNow,
                CreatedBy = actorId
            };
            var allocationSnapshots = reversals.Select(item =>
                new FinancialAdjustmentAllocation
                {
                    Id = Guid.NewGuid(),
                    SocietyId = societyId,
                    FinancialAdjustmentId = adjustment.Id,
                    OriginalAllocationId = item.Id,
                    InvoiceId = item.InvoiceId,
                    InvoiceLineId = item.InvoiceLineId,
                    LineAmount = -item.LineAmount,
                    TaxAmount = -item.TaxAmount,
                    Amount = -item.Amount,
                    CreatedAt = _clock.UtcNow
                }).ToList();
            await AddAdjustmentAsync(adjustment, allocationSnapshots, cancellationToken);
            await UpdateInvoiceStatusesAsync(
                societyId, reversals.Select(item => item.InvoiceId).Distinct(),
                cancellationToken);
            StageAudit(actorId, traceId, "Adjust", "FinancialAdjustment",
                societyId, adjustment.Id);
            return new FinancialAdjustmentRecord(
                adjustment.Id, adjustment.OriginalPaymentId,
                adjustment.ReplacementPaymentId, adjustment.Reason,
                originalSnapshot, correction, adjustment.CreatedAt);
        }

        public async Task<FinancialAdjustmentPage> ListAdjustmentsAsync(
            string userId, IReadOnlyList<string> roles, Guid societyId,
            int page, int pageSize, CancellationToken cancellationToken)
        {
            _workflows.ValidatePage(page, pageSize);
            var rows = await _database.QueryAsync<FinancialAdjustmentRow>(
                @"SELECT ""Id"", ""OriginalPaymentId"", ""ReplacementPaymentId"",
                         ""Reason"", ""OriginalSnapshot"", ""CorrectionSnapshot"", ""CreatedAt""
                  FROM ""FinancialAdjustments"" WHERE ""SocietyId"" = @SocietyId
                  ORDER BY ""CreatedAt"" DESC, ""Id""
                  OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new
                {
                    SocietyId = societyId,
                    Offset = _workflows.CheckedOffset(page, pageSize),
                    PageSize = pageSize
                }, cancellationToken);
            var items = rows.Select(row => new FinancialAdjustmentRecord(
                row.Id, row.OriginalPaymentId, row.ReplacementPaymentId, row.Reason,
                JsonConvert.DeserializeObject<FinancialPaymentSnapshot>(row.OriginalSnapshot),
                JsonConvert.DeserializeObject<FinancialPaymentSnapshot>(row.CorrectionSnapshot),
                row.CreatedAt)).ToList();
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""FinancialAdjustments""
                  WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            return new FinancialAdjustmentPage(items, page, pageSize, total);
        }

        public async Task ApplyToInvoiceAsync(
            string actorId, string traceId, Guid invoiceId, Guid societyId,
            Guid flatId, CancellationToken cancellationToken)
        {
            await _database.AcquireFinancialLockAsync(
                FinancialLockResource.Flat(flatId), cancellationToken);
            await ApplyAvailableAdvanceAsync(
                societyId, flatId, actorId,
                invoiceId == Guid.Empty ? (Guid?)null : invoiceId,
                cancellationToken);
            await UpdateInvoiceStatusesAsync(
                societyId, new[] { invoiceId }, cancellationToken);
            StageAudit(actorId, traceId, "ApplyAdvance", "Invoice",
                societyId, invoiceId);
        }

        private async Task ApplyAvailableAdvanceAsync(
            Guid societyId, Guid flatId, string actorId, Guid? invoiceId,
            CancellationToken cancellationToken)
        {
            var lots = await _database.QueryAsync<AdvanceLotRow>(
                @"SELECT ""SourcePaymentId"" AS ""PaymentId"",
                         SUM(""Amount"") AS ""Available"",
                         MIN(""CreatedAt"") AS ""Oldest""
                  FROM ""AdvanceMovements""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                    AND ""SourcePaymentId"" IS NOT NULL
                  GROUP BY ""SourcePaymentId""
                  HAVING SUM(""Amount"") > 0
                  ORDER BY MIN(""CreatedAt""), ""SourcePaymentId""",
                new { SocietyId = societyId, FlatId = flatId },
                cancellationToken);
            foreach (var lot in lots)
            {
                var paymentRow = await LoadPaymentRowAsync(
                    societyId, lot.PaymentId, cancellationToken);
                if (paymentRow == null)
                    continue;
                var payment = new Payment
                {
                    Id = paymentRow.Id,
                    SocietyId = paymentRow.SocietyId,
                    FlatId = paymentRow.FlatId,
                    PaymentDate = CivilDate.FromDateTime(paymentRow.PaymentDate),
                    Amount = paymentRow.Amount,
                    Currency = paymentRow.Currency,
                    Mode = paymentRow.Mode,
                    PayerReference = paymentRow.PayerReference,
                    ExternalReference = paymentRow.ExternalReference,
                    Status = PaymentStatus.Recorded,
                    CreatedAt = paymentRow.CreatedAt,
                    CreatedBy = paymentRow.CreatedBy
                };
                var allocations = await AllocateAsync(
                    payment, PaymentAllocationSource.Advance, invoiceId,
                    cancellationToken);
                foreach (var allocation in allocations)
                {
                    await InsertAllocationAsync(allocation, cancellationToken);
                    await AddAdvanceConsumptionAsync(
                        actorId, allocation, cancellationToken);
                }
                await UpdateInvoiceStatusesAsync(
                    societyId, allocations.Select(item => item.InvoiceId).Distinct(),
                    cancellationToken);
            }
        }

        private async Task<List<PaymentAllocation>> AllocateAsync(
            Payment payment, PaymentAllocationSource source,
            Guid? targetInvoiceId,
            CancellationToken cancellationToken)
        {
            var available = payment.Amount;
            var allocations = new List<PaymentAllocation>();
            var invoices = await _database.QueryAsync<Guid>(
                @"SELECT ""Id"" FROM ""Invoices""
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                    AND ""Status"" <> 'Cancelled'
                    AND (@InvoiceId IS NULL OR ""Id"" = @InvoiceId)
                  ORDER BY ""DueDate"", ""IssueDate"", ""Id""",
                new
                {
                    payment.SocietyId,
                    payment.FlatId,
                    InvoiceId = targetInvoiceId
                }, cancellationToken);
            foreach (var invoiceId in invoices)
            {
                if (available <= 0)
                    break;
                var next = await AllocateInvoiceAsync(
                    payment, invoiceId, available, source, cancellationToken);
                allocations.AddRange(next);
                available -= next.Sum(item => item.Amount);
                if (available <= 0)
                    break;
                var settled = await _penalties.SettleAsync(
                    payment.CreatedBy, payment.SocietyId, invoiceId, payment.Id,
                    available, payment.PaymentDate, source, cancellationToken);
                available -= settled;
            }
            return allocations;
        }

        private async Task<List<PaymentAllocation>> AllocateInvoiceAsync(
            Payment payment, Guid invoiceId, decimal available,
            PaymentAllocationSource source, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<InvoiceLineOutstandingRow>(
                "SELECT l.\"Id\" AS \"LineId\", " +
                "l.\"Amount\" - COALESCE(a.line, 0) - COALESCE(r.line, 0) AS \"LineOutstanding\", " +
                "l.\"TaxAmount\" - COALESCE(a.tax, 0) - COALESCE(r.tax, 0) AS \"TaxOutstanding\" " +
                "FROM \"InvoiceLines\" l " +
                "LEFT JOIN (SELECT \"InvoiceLineId\", SUM(\"LineAmount\") AS line, " +
                "SUM(\"TaxAmount\") AS tax FROM \"PaymentAllocations\" " +
                "WHERE \"InvoiceId\" = @InvoiceId AND \"SocietyId\" = @SocietyId " +
                "GROUP BY \"InvoiceLineId\") a ON a.\"InvoiceLineId\" = l.\"Id\" " +
                "LEFT JOIN (SELECT \"InvoiceLineId\", SUM(\"LineAmount\") AS line, " +
                "SUM(\"TaxAmount\") AS tax FROM \"FinancialAdjustmentAllocations\" " +
                "WHERE \"InvoiceId\" = @InvoiceId AND \"SocietyId\" = @SocietyId " +
                "GROUP BY \"InvoiceLineId\") r ON r.\"InvoiceLineId\" = l.\"Id\" " +
                "WHERE l.\"InvoiceId\" = @InvoiceId AND l.\"SocietyId\" = @SocietyId " +
                "AND l.\"LineCategory\" = 'Original' " +
                "AND (l.\"Amount\" - COALESCE(a.line, 0) - COALESCE(r.line, 0) + " +
                "l.\"TaxAmount\" - COALESCE(a.tax, 0) - COALESCE(r.tax, 0)) > 0 " +
                "ORDER BY l.\"CreatedAt\", l.\"Id\"",
                new
                {
                    InvoiceId = invoiceId,
                    payment.SocietyId
                }, cancellationToken);
            var result = new List<PaymentAllocation>();
            var remaining = available;
            foreach (var row in rows)
            {
                if (remaining <= 0)
                    break;
                var split = _workflows.SplitAllocation(
                    remaining, row.LineOutstanding, row.TaxOutstanding);
                if (split.Total <= 0)
                    continue;
                result.Add(new PaymentAllocation
                {
                    Id = Guid.NewGuid(),
                    SocietyId = payment.SocietyId,
                    FlatId = payment.FlatId,
                    PaymentId = payment.Id,
                    InvoiceId = invoiceId,
                    InvoiceLineId = row.LineId,
                    LineAmount = split.Line,
                    TaxAmount = split.Tax,
                    Amount = split.Total,
                    Source = source,
                    CreatedAt = _clock.UtcNow
                });
                remaining -= split.Total;
            }
            return result;
        }

        private async Task InsertAllocationAsync(
            PaymentAllocation allocation, CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                @"INSERT INTO ""PaymentAllocations""
                  (""Id"", ""SocietyId"", ""FlatId"", ""PaymentId"", ""InvoiceId"",
                   ""InvoiceLineId"", ""LineAmount"", ""TaxAmount"", ""Amount"",
                   ""Source"", ""CreatedAt"")
                  VALUES (@Id, @SocietyId, @FlatId, @PaymentId, @InvoiceId,
                          @InvoiceLineId, @LineAmount, @TaxAmount, @Amount,
                          @Source, @CreatedAt)",
                new
                {
                    allocation.Id,
                    allocation.SocietyId,
                    allocation.FlatId,
                    allocation.PaymentId,
                    allocation.InvoiceId,
                    allocation.InvoiceLineId,
                    allocation.LineAmount,
                    allocation.TaxAmount,
                    allocation.Amount,
                    Source = allocation.Source.ToString(),
                    allocation.CreatedAt
                }, cancellationToken);
        }

        private async Task AddAdvanceAsync(
            string actorId, Guid societyId, Guid flatId, Guid sourcePaymentId,
            decimal amount, AdvanceMovementKind kind,
            CancellationToken cancellationToken)
        {
            if (_database.ActiveTransaction == null)
                throw new InvalidOperationException("An active financial transaction is required.");
            await _database.ExecuteAsync(
                @"IF EXISTS (SELECT 1 FROM ""AdvanceBalances"" WITH (UPDLOCK, HOLDLOCK)
                             WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId)
                      UPDATE ""AdvanceBalances""
                      SET ""Amount"" = ""Amount"" + @Amount, ""UpdatedAt"" = @UpdatedAt
                      WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId;
                  ELSE
                      INSERT INTO ""AdvanceBalances"" (""Id"", ""SocietyId"", ""FlatId"", ""Amount"", ""UpdatedAt"")
                      VALUES (@Id, @SocietyId, @FlatId, @Amount, @UpdatedAt);",
                new
                {
                    Id = Guid.NewGuid(),
                    SocietyId = societyId,
                    FlatId = flatId,
                    Amount = amount,
                    UpdatedAt = _clock.UtcNow
                }, cancellationToken);
            var running = await GetAdvanceBalanceAsync(
                societyId, flatId, cancellationToken);
            await _database.ExecuteAsync(
                @"INSERT INTO ""AdvanceMovements""
                  (""Id"", ""SocietyId"", ""FlatId"", ""SourcePaymentId"", ""InvoiceId"",
                   ""PaymentAllocationId"", ""Kind"", ""Amount"", ""RunningBalance"",
                   ""CreatedAt"", ""CreatedBy"")
                  VALUES (@Id, @SocietyId, @FlatId, @SourcePaymentId, NULL, NULL,
                          @Kind, @Amount, @RunningBalance, @CreatedAt, @CreatedBy)",
                new
                {
                    Id = Guid.NewGuid(),
                    SocietyId = societyId,
                    FlatId = flatId,
                    SourcePaymentId = sourcePaymentId,
                    Kind = kind.ToString(),
                    Amount = amount,
                    RunningBalance = running,
                    CreatedAt = _clock.UtcNow,
                    CreatedBy = Guid.Parse(actorId)
                }, cancellationToken);
        }

        private async Task AddAdvanceConsumptionAsync(
            string actorId, PaymentAllocation allocation,
            CancellationToken cancellationToken)
        {
            await _database.ExecuteAsync(
                @"UPDATE ""AdvanceBalances""
                  SET ""Amount"" = ""Amount"" - @Amount, ""UpdatedAt"" = @UpdatedAt
                  WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId",
                new
                {
                    allocation.Amount,
                    UpdatedAt = _clock.UtcNow,
                    allocation.SocietyId,
                    allocation.FlatId
                }, cancellationToken);
            var running = await GetAdvanceBalanceAsync(
                allocation.SocietyId, allocation.FlatId, cancellationToken);
            if (running < 0)
                throw new InvalidOperationException(
                    "Advance allocation exceeded its balance.");
            await _database.ExecuteAsync(
                @"INSERT INTO ""AdvanceMovements""
                  (""Id"", ""SocietyId"", ""FlatId"", ""SourcePaymentId"", ""InvoiceId"",
                   ""PaymentAllocationId"", ""Kind"", ""Amount"", ""RunningBalance"",
                   ""CreatedAt"", ""CreatedBy"")
                  VALUES (@Id, @SocietyId, @FlatId, @SourcePaymentId, @InvoiceId,
                          @PaymentAllocationId, 'Consumption', @Amount, @RunningBalance,
                          @CreatedAt, @CreatedBy)",
                new
                {
                    Id = Guid.NewGuid(),
                    allocation.SocietyId,
                    allocation.FlatId,
                    SourcePaymentId = allocation.PaymentId,
                    allocation.InvoiceId,
                    PaymentAllocationId = allocation.Id,
                    Amount = -allocation.Amount,
                    RunningBalance = running,
                    CreatedAt = _clock.UtcNow,
                    CreatedBy = Guid.Parse(actorId)
                }, cancellationToken);
        }

        private async Task<bool> LockExternalReferenceAsync(
            Guid societyId, string externalReference,
            CancellationToken cancellationToken)
        {
            await _database.AcquireFinancialLockAsync(
                FinancialLockResource.ExternalReference(societyId, externalReference),
                cancellationToken);
            return true;
        }

        private async Task<decimal> InvoiceOutstandingAsync(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<InvoiceBalanceRow>(
                @"SELECT i.""Total"" AS ""Total"",
                         COALESCE(SUM(a.""Amount""), 0) +
                         COALESCE((SELECT SUM(r.""Amount"")
                                   FROM ""FinancialAdjustmentAllocations"" r
                                   WHERE r.""InvoiceId"" = i.""Id""
                                     AND r.""SocietyId"" = i.""SocietyId""), 0)
                           AS ""Allocated""
                  FROM ""Invoices"" i
                  LEFT JOIN ""PaymentAllocations"" a ON a.""InvoiceId"" = i.""Id""
                    AND a.""SocietyId"" = i.""SocietyId""
                  WHERE i.""Id"" = @InvoiceId AND i.""SocietyId"" = @SocietyId
                  GROUP BY i.""Id"", i.""SocietyId"", i.""Total""",
                new { InvoiceId = invoiceId, SocietyId = societyId },
                cancellationToken);
            var penalty = await _penalties.ProjectAsync(
                societyId, invoiceId, _clock.IndiaToday(), cancellationToken);
            return Math.Max(0, (row == null ? 0 : row.Total - row.Allocated)) +
                   penalty.Due;
        }

        private async Task UpdateInvoiceStatusesAsync(
            Guid societyId, IEnumerable<Guid> invoiceIds,
            CancellationToken cancellationToken)
        {
            foreach (var invoiceId in invoiceIds)
            {
                var row = await _database.QuerySingleAsync<InvoiceBalanceRow>(
                    @"SELECT i.""Total"" AS ""Total"",
                             COALESCE(SUM(a.""Amount""), 0) +
                             COALESCE((SELECT SUM(r.""Amount"")
                                       FROM ""FinancialAdjustmentAllocations"" r
                                       WHERE r.""InvoiceId"" = i.""Id""
                                         AND r.""SocietyId"" = i.""SocietyId""), 0)
                               AS ""Allocated""
                      FROM ""Invoices"" i
                      LEFT JOIN ""PaymentAllocations"" a ON a.""InvoiceId"" = i.""Id""
                      WHERE i.""Id"" = @InvoiceId AND i.""SocietyId"" = @SocietyId
                      GROUP BY i.""Id"", i.""SocietyId"", i.""Total""",
                    new { InvoiceId = invoiceId, SocietyId = societyId },
                    cancellationToken);
                var status = _workflows.DetermineInvoiceStatus(
                    row.Total - row.Allocated, row.Total);
                await _database.ExecuteAsync(
                    @"UPDATE ""Invoices"" SET ""Status"" = @Status
                      WHERE ""Id"" = @InvoiceId AND ""SocietyId"" = @SocietyId",
                    new
                    {
                        Status = status.ToString(),
                        InvoiceId = invoiceId,
                        SocietyId = societyId
                    }, cancellationToken);
            }
        }

        private async Task<PaymentRecord> ToPaymentRecordAsync(
            Guid societyId, Guid paymentId, CancellationToken cancellationToken)
        {
            var payment = await LoadPaymentRowAsync(
                societyId, paymentId, cancellationToken);
            var allocations = await _database.QueryAsync<PaymentAllocationRecord>(
                @"SELECT ""InvoiceId"", to_char(SUM(""Amount""), 'FM9999999999990.00') AS ""Amount""
                  FROM ""PaymentAllocations""
                  WHERE ""SocietyId"" = @SocietyId AND ""PaymentId"" = @PaymentId
                  GROUP BY ""InvoiceId"" ORDER BY ""InvoiceId""",
                new { SocietyId = societyId, PaymentId = paymentId },
                cancellationToken);
            var penalty = await _database.ExecuteScalarAsync<decimal?>(
                @"SELECT COALESCE(SUM(""Amount"" + ""TaxAmount""), 0)
                  FROM ""PenaltySettlements""
                  WHERE ""SocietyId"" = @SocietyId AND ""PaymentId"" = @PaymentId
                    AND ""ReversedAt"" IS NULL",
                new { SocietyId = societyId, PaymentId = paymentId },
                cancellationToken) ?? 0m;
            var advanceCreated = await _database.ExecuteScalarAsync<decimal?>(
                @"SELECT COALESCE(SUM(""Amount""), 0)
                  FROM ""AdvanceMovements""
                  WHERE ""SocietyId"" = @SocietyId AND ""SourcePaymentId"" = @PaymentId
                    AND ""Kind"" = 'Credit'",
                new { SocietyId = societyId, PaymentId = paymentId },
                cancellationToken) ?? 0m;
            var balance = await GetBalanceAsync(
                societyId, payment.FlatId, cancellationToken);
            return new PaymentRecord(
                payment.Id, payment.FlatId,
                CivilDate.FromDateTime(payment.PaymentDate).ToString(),
                Money(payment.Amount), Money(advanceCreated), Money(penalty),
                allocations, balance == null ? "0.00" : balance.Outstanding,
                payment.Currency);
        }

        private FinancialPaymentSnapshot SnapshotFromRecord(
            PaymentRow payment, PaymentRecord record)
        {
            return new FinancialPaymentSnapshot(
                payment.Id, payment.FlatId,
                CivilDate.FromDateTime(payment.PaymentDate).ToString(),
                Money(payment.Amount), payment.Currency, payment.Mode,
                payment.PayerReference, payment.ExternalReference, payment.Status,
                record.PenaltySettled, record.Allocations);
        }

        private Task RequireFlatAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            return RequireFlatCoreAsync(societyId, flatId, cancellationToken);
        }

        private async Task RequireFlatCoreAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            if (await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""Flats""
                      WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @FlatId",
                    new { SocietyId = societyId, FlatId = flatId },
                    cancellationToken) == 0)
                throw new PaymentValidationException(
                    "The flat does not belong to this society.");
        }

        private Task<PaymentRow> LoadPaymentRowAsync(
            Guid societyId, Guid paymentId, CancellationToken cancellationToken)
        {
            return _database.QuerySingleOrDefaultAsync<PaymentRow>(
                @"SELECT ""Id"", ""SocietyId"", ""FlatId"", ""PaymentDate"", ""Amount"",
                         ""Currency"", ""Mode"", ""PayerReference"", ""ExternalReference"",
                         ""Status"", ""CreatedAt"", LOWER(CONVERT(nvarchar(36), ""CreatedBy"")) AS ""CreatedBy"", ""ReversedAt"",
                         CAST(NULL AS nvarchar(200)) AS ""FlatIdentifier""
                  FROM ""Payments"" WITH (READCOMMITTED)
                  WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @PaymentId",
                new { SocietyId = societyId, PaymentId = paymentId },
                cancellationToken);
        }

        private static Payment ToPayment(PaymentRow row)
        {
            if (row == null)
                return null;
            return new Payment
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                FlatId = row.FlatId,
                PaymentDate = CivilDate.FromDateTime(row.PaymentDate),
                Amount = row.Amount,
                Currency = row.Currency,
                Mode = row.Mode,
                PayerReference = row.PayerReference,
                ExternalReference = row.ExternalReference,
                Status = (PaymentStatus)Enum.Parse(
                    typeof(PaymentStatus), row.Status),
                CreatedAt = row.CreatedAt,
                CreatedBy = row.CreatedBy,
                ReversedAt = row.ReversedAt
            };
        }

        private static PaymentAllocation ToAllocation(AllocationRow row)
        {
            return new PaymentAllocation
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                FlatId = row.FlatId,
                PaymentId = row.PaymentId,
                InvoiceId = row.InvoiceId,
                InvoiceLineId = row.InvoiceLineId,
                LineAmount = row.LineAmount,
                TaxAmount = row.TaxAmount,
                Amount = row.Amount,
                Source = (PaymentAllocationSource)Enum.Parse(
                    typeof(PaymentAllocationSource), row.Source),
                CreatedAt = row.CreatedAt
            };
        }

        private async Task ExecuteAsync(
            string sql, object parameters, CancellationToken cancellationToken)
        {
            if (await _database.ExecuteAsync(sql, parameters, cancellationToken) != 1)
                throw new InvalidOperationException(
                    "The expected payment database change was not made.");
        }

        private void StageAudit(
            string actorId, string traceId, string action, string resource,
            Guid societyId, Guid resourceId)
        {
            _audit.Stage(new AuditEvent
            {
                Id = Guid.NewGuid(),
                ActorId = actorId,
                SocietyId = societyId,
                Action = action,
                ResourceType = resource,
                ResourceId = resourceId,
                OccurredAt = _clock.UtcNow,
                Outcome = AuditOutcome.Succeeded,
                TraceId = traceId
            });
        }

        private static string Money(decimal amount)
        {
            return amount.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static string AmountInWords(decimal amount)
        {
            return Money(amount) + " Indian Rupees";
        }

        private sealed class PaymentRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public Guid FlatId { get; set; }
            public string FlatIdentifier { get; set; }
            public DateTime PaymentDate { get; set; }
            public decimal Amount { get; set; }
            public string Currency { get; set; }
            public string Mode { get; set; }
            public string PayerReference { get; set; }
            public string ExternalReference { get; set; }
            public string Status { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
            public string CreatedBy { get; set; }
            public DateTimeOffset? ReversedAt { get; set; }
        }

        private sealed class AllocationRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public Guid FlatId { get; set; }
            public Guid PaymentId { get; set; }
            public Guid InvoiceId { get; set; }
            public Guid InvoiceLineId { get; set; }
            public decimal LineAmount { get; set; }
            public decimal TaxAmount { get; set; }
            public decimal Amount { get; set; }
            public string Source { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
        }

        private sealed class InvoiceLineOutstandingRow
        {
            public Guid LineId { get; set; }
            public decimal LineOutstanding { get; set; }
            public decimal TaxOutstanding { get; set; }
        }

        private sealed class FlatBalanceRow
        {
            public Guid FlatId { get; set; }
            public string FlatIdentifier { get; set; }
            public decimal OriginalInvoiced { get; set; }
        }

        private sealed class ReceiptContextRow
        {
            public string SocietyName { get; set; }
            public string SocietyAddress { get; set; }
            public string FlatIdentifier { get; set; }
        }

        private sealed class ReceiptAllocationRow
        {
            public Guid InvoiceId { get; set; }
            public string BillNo { get; set; }
            public decimal Amount { get; set; }
            public decimal PenaltySettled { get; set; }
        }

        private sealed class FinancialAdjustmentRow
        {
            public Guid Id { get; set; }
            public Guid OriginalPaymentId { get; set; }
            public Guid? ReplacementPaymentId { get; set; }
            public string Reason { get; set; }
            public string OriginalSnapshot { get; set; }
            public string CorrectionSnapshot { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
        }

        private sealed class InvoiceBalanceRow
        {
            public decimal Total { get; set; }
            public decimal Allocated { get; set; }
        }

        private sealed class AdvanceLotRow
        {
            public Guid PaymentId { get; set; }
            public decimal Available { get; set; }
            public DateTimeOffset Oldest { get; set; }
        }
    }
}
