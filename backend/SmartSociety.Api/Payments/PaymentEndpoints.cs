using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SmartSociety.Api.Auth;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Payments;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Notifications;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSociety.Infrastructure.Finance;
using SmartSociety.Infrastructure.Persistence;
using SmartSociety.Infrastructure.Security;

namespace SmartSociety.Api.Payments;

public static class PaymentEndpoints
{
    private const string RecordOperation = "PaymentRecord";
    private const string AdjustmentOperation = "FinancialAdjustment";
    private const string UpiReconciliationOperation = "UpiPaymentReconciliation";
    private static readonly JsonSerializerOptions JsonOptions = Serialization.JsonOptions.Create();

    public static void MapPaymentEndpoints(this WebApplication app)
    {
        var root = app.MapGroup("/api/v1/societies/{societyId:guid}").RequireAuthorization();
        root.MapPost("/payments", RecordPayment);
        root.MapGet("/payments", ListPayments);
        root.MapGet("/upi-payment-requests/{reference}", GetUpiPaymentRequest);
        root.MapPost("/payment-reconciliations", ReconcileUpiPayment);
        root.MapGet("/payments/{paymentId:guid}/receipt-details", GetReceiptDetails);
        root.MapGet("/payments/{paymentId:guid}/receipt", GetReceipt);
        root.MapGet("/flats/{flatId:guid}/balance", GetBalance);
        root.MapPost("/financial-adjustments", CreateAdjustment);
        root.MapGet("/financial-adjustments", ListAdjustments);
    }

    private static async Task<IResult> RecordPayment(
        Guid societyId, RecordPaymentRequest request, HttpContext context,
        SocietyAuthorization authorization, IPaymentService payments,
        IPaymentNotifications notifications, NotificationWorkflows notificationWorkflows,
        SocietyDbContext db,
        FinancialTransaction transaction, ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        CreatePayment parsed;
        try
        {
            parsed = ParsePayment(request);
            if (string.IsNullOrWhiteSpace(request.SubmissionIdentifier) ||
                request.SubmissionIdentifier.Trim().Length > 200)
                throw new PaymentValidationException(
                    "Submission identifier must contain at most 200 characters.");
        }
        catch (PaymentValidationException exception)
        {
            return await Invalid(
                context, "Record", BillingResourcePolicy.Payment, societyId, societyId,
                exception.Message);
        }

        var authRequest = new SocietyAuthorizationRequest(
            Actor(context), societyId, BillingResourcePolicy.Payment, "Create", societyId);
        var fingerprint = Fingerprint(new
        {
            request.FlatId, Amount = Money(parsed.Amount), Date = request.PaymentDate,
            parsed.Mode, parsed.PayerReference, parsed.ExternalReference
        });
        FinancialSubmissionResult result;
        try
        {
            result = await transaction.ExecuteAsync(
                new FinancialSubmissionScope(
                    societyId, Actor(context), RecordOperation, request.SubmissionIdentifier.Trim(),
                    fingerprint, context.TraceIdentifier),
                token => authorization.IsAllowedAsync(authRequest, token),
                async token =>
                {
                    var outcome = await payments.RecordAsync(
                        Actor(context), context.TraceIdentifier, societyId, parsed, token);
                    return new FinancialOutcome(
                        StatusCodes.Status201Created, JsonSerializer.Serialize(outcome, JsonOptions));
                }, cancellationToken);
        }
        catch (PaymentValidationException exception)
        {
            return await Invalid(
                context, "Record", BillingResourcePolicy.Payment, societyId, societyId,
                exception.Message);
        }
        AccessAudit.MarkRecorded(context);
        var logger = loggerFactory.CreateLogger(nameof(PaymentEndpoints));
        if (notificationWorkflows.ShouldDispatch(result) &&
            result.Outcome?.JsonBody is { } outcomeJson)
        {
            await DispatchPaymentNotificationAsync(
                societyId, outcomeJson, payments, notifications, db, logger,
                context.TraceIdentifier);
        }
        return ToFinancialResult(result);
    }

    private static async Task<IResult> ListPayments(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, ISocietyPermissionReader permissions,
        IPaymentService payments, CancellationToken cancellationToken)
    {
        var request = AuthRequest(context, societyId, BillingResourcePolicy.Payment, "Read", societyId);
        if (!await authorization.IsAllowedAsync(request, cancellationToken))
            return await Denied(context, "Read", BillingResourcePolicy.Payment, societyId, societyId);
        try
        {
            var roles = await permissions.GetGrantedRolesAsync(request, cancellationToken);
            var result = await payments.ListAsync(
                Actor(context), roles, societyId, page ?? 1, pageSize ?? 20, cancellationToken);
            await AccessAudit.RecordAsync(
                context, Actor(context), "Read", BillingResourcePolicy.Payment,
                AuditOutcome.Allowed, societyId, societyId);
            context.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(result);
        }
        catch (PaymentValidationException exception)
        {
            return await Invalid(
                context, "Read", BillingResourcePolicy.Payment, societyId, societyId,
                exception.Message);
        }
    }

    private static async Task<IResult> GetUpiPaymentRequest(
        Guid societyId, string reference, HttpContext context,
        SocietyAuthorization authorization, IInvoicePaymentRequestService paymentRequests,
        IInvoiceService invoices, IPaymentService payments, CancellationToken cancellationToken)
    {
        if (!await authorization.IsAllowedAsync(
                AuthRequest(context, societyId, BillingResourcePolicy.Payment, "Create", societyId),
                cancellationToken))
            return await Denied(
                context, "ReadUpiPaymentRequest", "InvoicePaymentRequest", societyId, societyId);

        var request = await paymentRequests.GetByReferenceAsync(
            societyId, reference, cancellationToken);
        if (request is null)
            return await Denied(
                context, "ReadUpiPaymentRequest", "InvoicePaymentRequest", societyId, societyId);
        var invoice = await invoices.GetInvoiceAsync(
            societyId, request.InvoiceId, cancellationToken);
        if (invoice is not null)
        {
            await paymentRequests.EnsureCurrentAsync(societyId, invoice, cancellationToken);
            var refreshedRequest = await paymentRequests.GetByReferenceAsync(
                societyId, reference, cancellationToken);
            if (refreshedRequest is null)
                return await Denied(
                    context, "ReadUpiPaymentRequest", "InvoicePaymentRequest", societyId, societyId);
            request = refreshedRequest;
            invoice = await invoices.GetInvoiceAsync(
                societyId, request.InvoiceId, cancellationToken);
        }
        var flatBalance = await payments.GetBalanceAsync(
            societyId, request.FlatId, cancellationToken);
        if (invoice is null || flatBalance is null)
            return await Denied(
                context, "ReadUpiPaymentRequest", "InvoicePaymentRequest", societyId, societyId);

        await AccessAudit.RecordAsync(
            context, Actor(context), "ReadUpiPaymentRequest", "InvoicePaymentRequest",
            AuditOutcome.Allowed, societyId, request.RequestId);
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new
        {
            request,
            invoice = new
            {
                id = invoice.Id,
                flatId = invoice.FlatId,
                status = invoice.Status,
                outstanding = Money(invoice.TotalPayable),
                currency = invoice.Currency
            },
            flatBalance = new
            {
                outstanding = flatBalance.Outstanding,
                advance = flatBalance.Advance,
                currency = "INR"
            }
        });
    }

    private static async Task<IResult> ReconcileUpiPayment(
        Guid societyId, ReconcileUpiPaymentRequest request, HttpContext context,
        SocietyAuthorization authorization, IInvoicePaymentRequestService paymentRequests,
        IPaymentService payments, IPaymentNotifications notifications,
        NotificationWorkflows notificationWorkflows, SocietyDbContext db,
        FinancialTransaction transaction, ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RequestReference) ||
            request.RequestReference.Trim().Length > 35 ||
            string.IsNullOrWhiteSpace(request.BankTransactionId) ||
            request.BankTransactionId.Trim().Length > 200 ||
            !CivilDate.TryParseExact(request.StatementDate, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var statementDate) ||
            !decimal.TryParse(request.Amount?.Trim(), NumberStyles.Number,
                CultureInfo.InvariantCulture, out var amount) ||
            !string.Equals(Money(amount), request.Amount.Trim(), StringComparison.Ordinal))
            return await Invalid(
                context, "ReconcileUPI", "InvoicePaymentRequest", societyId, societyId,
                "Provide a valid request reference, bank transaction ID, YYYY-MM-DD statement date, and decimal amount.");

        var authRequest = AuthRequest(
            context, societyId, BillingResourcePolicy.Payment, "Create", societyId);
        if (!await authorization.IsAllowedAsync(authRequest, cancellationToken))
            return await Denied(
                context, "ReconcileUPI", "InvoicePaymentRequest", societyId, societyId);
        var reference = request.RequestReference.Trim();
        if (await paymentRequests.GetByReferenceAsync(
                societyId, reference, cancellationToken) is null)
            return await Denied(
                context, "ReconcileUPI", "InvoicePaymentRequest", societyId, societyId);

        FinancialSubmissionResult result;
        try
        {
            var parsed = new CreateUpiPaymentReconciliation(
                reference, request.BankTransactionId.Trim(), statementDate, amount);
            result = await transaction.ExecuteAsync(
                new FinancialSubmissionScope(
                    societyId, Actor(context), UpiReconciliationOperation,
                    Guid.NewGuid().ToString("N"), Fingerprint(parsed), context.TraceIdentifier),
                token => authorization.IsAllowedAsync(authRequest, token),
                async token =>
                {
                    var reconciliation = await payments.ReconcileUpiAsync(
                        Actor(context), context.TraceIdentifier, societyId, parsed, token)
                        ?? throw new InvalidOperationException(
                            "The verified UPI reference disappeared during reconciliation.");
                    return new FinancialOutcome(
                        StatusCodes.Status201Created,
                        JsonSerializer.Serialize(reconciliation, JsonOptions));
                }, cancellationToken);
        }
        catch (DuplicatePaymentReferenceException)
        {
            await AccessAudit.RecordAsync(
                context, Actor(context), "ReconcileUPI", "InvoicePaymentRequest",
                AuditOutcome.Denied, societyId, societyId);
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The bank transaction ID has already been recorded in this society.");
        }
        catch (PaymentValidationException exception)
        {
            return await Invalid(
                context, "ReconcileUPI", "InvoicePaymentRequest", societyId, societyId,
                exception.Message);
        }

        if (result.Disposition == FinancialSubmissionDisposition.Denied)
            return await Denied(
                context, "ReconcileUPI", "InvoicePaymentRequest", societyId, societyId);
        AccessAudit.MarkRecorded(context);
        var logger = loggerFactory.CreateLogger(nameof(PaymentEndpoints));
        if (notificationWorkflows.ShouldDispatch(result) &&
            result.Outcome?.JsonBody is { } outcomeJson)
        {
            try
            {
                var reconciliation = JsonSerializer.Deserialize<UpiPaymentReconciliationRecord>(
                    outcomeJson, JsonOptions)
                    ?? throw new InvalidOperationException(
                        "The committed UPI reconciliation could not be read for notification dispatch.");
                await DispatchPaymentNotificationByIdAsync(
                    societyId, reconciliation.PaymentId, payments, notifications, db,
                    logger, context.TraceIdentifier);
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "UPI payment notification dispatch failed after financial commit; trace {TraceId}.",
                    context.TraceIdentifier);
            }
        }
        return ToFinancialResult(result);
    }

    private static async Task<IResult> GetReceipt(
        Guid societyId, Guid paymentId, HttpContext context,
        SocietyAuthorization authorization, IPaymentService payments,
        CancellationToken cancellationToken)
    {
        if (!await authorization.IsAllowedAsync(
                AuthRequest(context, societyId, BillingResourcePolicy.Payment, "Read", paymentId),
                cancellationToken))
            return await Denied(context, "DownloadReceipt", "PaymentReceipt", societyId, paymentId);
        var pdf = await payments.GetReceiptAsync(societyId, paymentId, cancellationToken);
        if (pdf is null)
            return await Denied(context, "DownloadReceipt", "PaymentReceipt", societyId, paymentId);
        await AccessAudit.RecordAsync(
            context, Actor(context), "DownloadReceipt", "PaymentReceipt",
            AuditOutcome.Allowed, societyId, paymentId);
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.File(pdf, "application/pdf", $"receipt-{paymentId:D}.pdf");
    }

    private static async Task<IResult> GetReceiptDetails(
        Guid societyId, Guid paymentId, HttpContext context,
        SocietyAuthorization authorization, IPaymentService payments,
        CancellationToken cancellationToken)
    {
        if (!await authorization.IsAllowedAsync(
                AuthRequest(context, societyId, BillingResourcePolicy.Payment, "Read", paymentId),
                cancellationToken))
            return await Denied(context, "ReadReceiptDetails", "PaymentReceipt", societyId, paymentId);
        var details = await payments.GetReceiptDetailAsync(societyId, paymentId, cancellationToken);
        if (details is null)
            return await Denied(context, "ReadReceiptDetails", "PaymentReceipt", societyId, paymentId);
        await AccessAudit.RecordAsync(
            context, Actor(context), "ReadReceiptDetails", "PaymentReceipt",
            AuditOutcome.Allowed, societyId, paymentId);
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(details);
    }

    private static async Task<IResult> GetBalance(
        Guid societyId, Guid flatId, HttpContext context,
        SocietyAuthorization authorization, IPaymentService payments,
        CancellationToken cancellationToken)
    {
        if (!await authorization.IsAllowedAsync(
                AuthRequest(context, societyId, BillingResourcePolicy.FlatBalance, "Read", flatId),
                cancellationToken))
            return await Denied(context, "Read", BillingResourcePolicy.FlatBalance, societyId, flatId);
        var balance = await payments.GetBalanceAsync(societyId, flatId, cancellationToken);
        if (balance is null)
            return await Denied(context, "Read", BillingResourcePolicy.FlatBalance, societyId, flatId);
        await AccessAudit.RecordAsync(
            context, Actor(context), "Read", BillingResourcePolicy.FlatBalance,
            AuditOutcome.Allowed, societyId, flatId);
        context.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(balance);
    }

    private static async Task<IResult> CreateAdjustment(
        Guid societyId, CreateAdjustmentRequest request, HttpContext context,
        SocietyAuthorization authorization, IPaymentService payments,
        IPaymentNotifications notifications, NotificationWorkflows notificationWorkflows,
        SocietyDbContext db,
        FinancialTransaction transaction, ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (request.OriginalPaymentId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.SubmissionIdentifier) ||
            request.SubmissionIdentifier.Trim().Length > 200)
            return await Invalid(
                context, "Create", BillingResourcePolicy.FinancialAdjustment,
                societyId, societyId, "Original payment and submission identifier are required.");
        var authRequest = new SocietyAuthorizationRequest(
            Actor(context), societyId, BillingResourcePolicy.FinancialAdjustment,
            "Create", societyId);
        var fingerprint = Fingerprint(new
        {
            request.OriginalPaymentId, request.Reason, request.Replacement
        });
        FinancialSubmissionResult result;
        try
        {
            result = await transaction.ExecuteAsync(
                new FinancialSubmissionScope(
                    societyId, Actor(context), AdjustmentOperation,
                    request.SubmissionIdentifier.Trim(), fingerprint, context.TraceIdentifier),
                token => authorization.IsAllowedAsync(authRequest, token),
                async token =>
                {
                    PaymentCorrection? replacement = request.Replacement is null ? null :
                        new PaymentCorrection(
                            request.Replacement.FlatId, request.Replacement.Amount,
                            request.Replacement.PaymentDate, request.Replacement.Mode,
                            request.Replacement.PayerReference,
                            request.Replacement.ExternalReference);
                    var outcome = await payments.AdjustAsync(
                        Actor(context), context.TraceIdentifier, societyId,
                        new CreateFinancialAdjustment(
                            request.OriginalPaymentId, request.Reason, replacement), token);
                    return new FinancialOutcome(
                        StatusCodes.Status201Created, JsonSerializer.Serialize(outcome, JsonOptions));
                }, cancellationToken);
        }
        catch (PaymentValidationException exception)
        {
            return await Invalid(
                context, "Create", BillingResourcePolicy.FinancialAdjustment,
                societyId, societyId, exception.Message);
        }
        AccessAudit.MarkRecorded(context);
        var logger = loggerFactory.CreateLogger(nameof(PaymentEndpoints));
        if (notificationWorkflows.ShouldDispatch(result) &&
            result.Outcome?.JsonBody is { } outcomeJson)
        {
            try
            {
                var adjustment = JsonSerializer.Deserialize<FinancialAdjustmentRecord>(
                    outcomeJson, JsonOptions)
                    ?? throw new InvalidOperationException(
                        "The committed adjustment result could not be read for notification dispatch.");
                if (adjustment.ReplacementPaymentId is Guid replacementPaymentId)
                {
                    await DispatchPaymentNotificationByIdAsync(
                        societyId, replacementPaymentId, payments, notifications, db,
                        logger, context.TraceIdentifier);
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Payment adjustment notification dispatch failed after financial commit; trace {TraceId}.",
                    context.TraceIdentifier);
            }
        }
        return ToFinancialResult(result);
    }

    private static async Task DispatchPaymentNotificationAsync(
        Guid societyId, string outcomeJson, IPaymentService payments,
        IPaymentNotifications notifications, SocietyDbContext db,
        ILogger logger, string traceId)
    {
        try
        {
            var payment = JsonSerializer.Deserialize<PaymentRecord>(outcomeJson, JsonOptions)
                ?? throw new InvalidOperationException(
                    "The committed payment result could not be read for notification dispatch.");
            await DispatchPaymentNotificationByIdAsync(
                societyId, payment.Id, payments, notifications, db, logger, traceId);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Payment notification dispatch failed after financial commit; trace {TraceId}.",
                traceId);
        }
    }

    private static async Task DispatchPaymentNotificationByIdAsync(
        Guid societyId, Guid paymentId, IPaymentService payments,
        IPaymentNotifications notifications, SocietyDbContext db,
        ILogger logger, string traceId)
    {
        try
        {
            var receipt = await payments.GetReceiptDetailAsync(
                societyId, paymentId, CancellationToken.None)
                ?? throw new InvalidOperationException(
                    "The committed payment receipt could not be loaded for notification dispatch.");
            var receiptPdf = await payments.GetReceiptAsync(
                societyId, paymentId, CancellationToken.None)
                ?? throw new InvalidOperationException(
                    "The committed payment receipt PDF could not be generated for notification dispatch.");
            await notifications.SendRecordedAsync(
                societyId, receipt, receiptPdf, CancellationToken.None);
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Payment notification dispatch failed after financial commit; trace {TraceId}.",
                traceId);
        }
    }

    private static async Task<IResult> ListAdjustments(
        Guid societyId, int? page, int? pageSize, HttpContext context,
        SocietyAuthorization authorization, ISocietyPermissionReader permissions,
        IPaymentService payments, CancellationToken cancellationToken)
    {
        var request = AuthRequest(
            context, societyId, BillingResourcePolicy.FinancialAdjustment, "Read", societyId);
        if (!await authorization.IsAllowedAsync(request, cancellationToken))
            return await Denied(
                context, "Read", BillingResourcePolicy.FinancialAdjustment, societyId, societyId);
        try
        {
            var roles = await permissions.GetGrantedRolesAsync(request, cancellationToken);
            var result = await payments.ListAdjustmentsAsync(
                Actor(context), roles, societyId, page ?? 1, pageSize ?? 20, cancellationToken);
            await AccessAudit.RecordAsync(
                context, Actor(context), "Read", BillingResourcePolicy.FinancialAdjustment,
                AuditOutcome.Allowed, societyId, societyId);
            context.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(result);
        }
        catch (PaymentValidationException exception)
        {
            return await Invalid(
                context, "Read", BillingResourcePolicy.FinancialAdjustment, societyId,
                societyId, exception.Message);
        }
    }

    private static CreatePayment ParsePayment(RecordPaymentRequest request) =>
        new(
            request.FlatId,
            decimal.TryParse(request.Amount, NumberStyles.Number, CultureInfo.InvariantCulture,
                out var amount) ? amount :
                throw new PaymentValidationException("Amount must be a decimal string."),
            CivilDate.TryParseExact(request.PaymentDate, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date :
                throw new PaymentValidationException("Payment date must use YYYY-MM-DD."),
            request.Mode, request.PayerReference, request.ExternalReference);

    private static IResult ToFinancialResult(FinancialSubmissionResult result) =>
        result.Disposition switch
        {
            FinancialSubmissionDisposition.Committed or FinancialSubmissionDisposition.Replayed =>
                Results.Text(result.Outcome!.JsonBody, "application/json",
                    statusCode: result.Outcome.StatusCode),
            FinancialSubmissionDisposition.Conflict =>
                Results.Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "The submission identifier was reused with different content."),
            _ => Results.NotFound()
        };

    private static SocietyAuthorizationRequest AuthRequest(
        HttpContext context, Guid societyId, string resource, string action, Guid resourceId) =>
        new(Actor(context), societyId, resource, action, resourceId);

    private static async Task<IResult> Denied(
        HttpContext context, string action, string resource, Guid societyId, Guid resourceId)
    {
        await AccessAudit.RecordAsync(
            context, Actor(context), action, resource, AuditOutcome.Denied, societyId, resourceId);
        return Results.NotFound();
    }

    private static async Task<IResult> Invalid(
        HttpContext context, string action, string resource, Guid societyId, Guid resourceId,
        string detail)
    {
        await AccessAudit.RecordAsync(
            context, Actor(context), action, resource, AuditOutcome.Denied, societyId, resourceId);
        return Results.Problem(statusCode: 400, title: "Invalid request.", detail: detail);
    }

    private static string Fingerprint(object value) =>
        Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, JsonOptions))));

    private static string Money(decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Actor(HttpContext context) =>
        context.User.FindFirstValue("sub") ??
        throw new InvalidOperationException("An authenticated actor is required.");
}

public sealed record RecordPaymentRequest(
    Guid FlatId, string Amount, string PaymentDate, string Mode, string PayerReference,
    string? ExternalReference, string SubmissionIdentifier);

public sealed record CreateAdjustmentRequest(
    Guid OriginalPaymentId, string Reason, ReplacementPaymentRequest? Replacement,
    string SubmissionIdentifier);

public sealed record ReconcileUpiPaymentRequest(
    string RequestReference, string BankTransactionId, string StatementDate, string Amount);

public sealed record ReplacementPaymentRequest(
    Guid FlatId, string Amount, string PaymentDate, string Mode, string PayerReference,
    string? ExternalReference);
