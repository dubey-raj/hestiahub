using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using Newtonsoft.Json;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Payments;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSocietynet48.Api.Auditing;
using SmartSocietynet48.Api.Logging;
using SmartSocietynet48.Api.Serialization;

namespace SmartSocietynet48.Api.Controllers
{
    [RoutePrefix("api/v1/societies/{societyId:guid}")]
    public sealed class PaymentController : CompatibilityController
    {
        [HttpPost]
        [Route("payments")]
        [Authorize]
        public async Task<HttpResponseMessage> RecordPayment(
            Guid societyId, RecordPaymentRequest request,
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
                return Invalid(exception.Message);
            }
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "Payment", "Create", societyId);
            var result = await Services.Financial.ExecuteAsync(
                new FinancialSubmissionScope(
                    societyId, Actor, "PaymentRecord",
                    request.SubmissionIdentifier.Trim(),
                    Fingerprint(new
                    {
                        request.FlatId,
                        Amount = parsed.Amount.ToString(
                            "0.00", CultureInfo.InvariantCulture),
                        Date = request.PaymentDate,
                        parsed.Mode,
                        parsed.PayerReference,
                        parsed.ExternalReference
                    }),
                    RequestAudit.TraceId(Request)),
                token => Services.Authorization.IsAllowedAsync(
                    authorization, token),
                async token =>
                {
                    var payment = await Services.Payments.RecordAsync(
                        Actor, RequestAudit.TraceId(Request), societyId,
                        parsed, token);
                    return new FinancialOutcome(
                        201, JsonConvert.SerializeObject(
                            payment, JsonConfiguration.Create()));
                }, cancellationToken);
            if (result.Disposition == FinancialSubmissionDisposition.Committed &&
                result.Outcome != null && result.Outcome.JsonBody != null)
            {
                Trace.TraceInformation(
                    "Payment notification dispatch started; payment submission={0}; trace={1}.",
                    request.SubmissionIdentifier, RequestAudit.TraceId(Request));
                try
                {
                    var payment =
                        JsonConvert.DeserializeObject<PaymentRecord>(
                            result.Outcome.JsonBody);
                    if (payment != null)
                    {
                        var details = await Services.Payments.GetReceiptDetailAsync(
                            societyId, payment.Id, CancellationToken.None);
                        var pdf = await Services.Payments.GetReceiptAsync(
                            societyId, payment.Id, CancellationToken.None);
                        if (details != null && pdf != null)
                        {
                            Trace.TraceInformation(
                                "Payment notification details ready; payment={0}; trace={1}.",
                                payment.Id, RequestAudit.TraceId(Request));
                            await Services.FinancialNotifications.SendRecordedAsync(
                                societyId, details, pdf, CancellationToken.None);
                        }
                        else
                            Trace.TraceWarning(
                                "Payment notification skipped; payment={0}; details={1}; pdf={2}; trace={3}.",
                                payment.Id, details != null, pdf != null,
                                RequestAudit.TraceId(Request));
                    }
                }
                catch (Exception exception)
                {
                    ServerExceptionLog.Write(
                        exception, Request, "PaymentNotification");
                    RequestAudit.Stage(
                        Request, "PaymentNotification", "Notification",
                        AuditOutcome.Failed, societyId);
                }
            }
            else
                Trace.TraceInformation(
                    "Payment notification not dispatched; disposition={0}; trace={1}.",
                    result.Disposition, RequestAudit.TraceId(Request));
            return FinancialResponse(result);
        }

        [HttpGet]
        [Route("payments")]
        [Authorize]
        public async Task<HttpResponseMessage> Payments(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "Payment", "Read", societyId);
            if (!await Services.Authorization.IsAllowedAsync(
                    authorization, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Payment", societyId, societyId);
            var roles = await Services.Access.GetGrantedRolesAsync(
                authorization, cancellationToken);
            var result = await Services.Payments.ListAsync(
                Actor, roles, societyId, page, pageSize, cancellationToken);
            AuditAllowed("Read", "Payment", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("upi-payment-requests/{reference}")]
        [Authorize]
        public async Task<HttpResponseMessage> UpiPaymentRequest(
            Guid societyId, string reference, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Payment", "Create", societyId, cancellationToken))
                return NotFoundWithAudit(
                    "ReadUpiPaymentRequest", "InvoicePaymentRequest",
                    societyId, societyId);
            var paymentRequest = await Services.Billing.GetByReferenceAsync(
                societyId, reference, cancellationToken);
            if (paymentRequest == null)
                return NotFoundWithAudit(
                    "ReadUpiPaymentRequest", "InvoicePaymentRequest",
                    societyId, societyId);
            var invoice = await Services.Billing.GetInvoiceAsync(
                societyId, paymentRequest.InvoiceId, cancellationToken);
            if (invoice != null)
            {
                await Services.Billing.EnsureCurrentAsync(
                    societyId, invoice, cancellationToken);
                paymentRequest = await Services.Billing.GetByReferenceAsync(
                    societyId, reference, cancellationToken);
                invoice = paymentRequest == null ? null :
                    await Services.Billing.GetInvoiceAsync(
                        societyId, paymentRequest.InvoiceId, cancellationToken);
            }
            var balance = paymentRequest == null ? null :
                await Services.Payments.GetBalanceAsync(
                    societyId, paymentRequest.FlatId, cancellationToken);
            if (paymentRequest == null || invoice == null || balance == null)
                return NotFoundWithAudit(
                    "ReadUpiPaymentRequest", "InvoicePaymentRequest",
                    societyId, societyId);
            AuditAllowed(
                "ReadUpiPaymentRequest", "InvoicePaymentRequest",
                societyId, paymentRequest.RequestId);
            return Request.CreateResponse(HttpStatusCode.OK, new
            {
                request = paymentRequest,
                invoice = new
                {
                    id = invoice.Id,
                    flatId = invoice.FlatId,
                    status = invoice.Status,
                    outstanding = invoice.TotalPayable.ToString(
                        "0.00", CultureInfo.InvariantCulture),
                    currency = invoice.Currency
                },
                flatBalance = new
                {
                    outstanding = balance.Outstanding,
                    advance = balance.Advance,
                    currency = "INR"
                }
            });
        }

        [HttpPost]
        [Route("payment-reconciliations")]
        [Authorize]
        public async Task<HttpResponseMessage> ReconcileUpi(
            Guid societyId, ReconcileUpiPaymentRequest request,
            CancellationToken cancellationToken)
        {
            CivilDate statementDate;
            decimal amount;
            if (request == null ||
                string.IsNullOrWhiteSpace(request.RequestReference) ||
                request.RequestReference.Trim().Length > 35 ||
                string.IsNullOrWhiteSpace(request.BankTransactionId) ||
                request.BankTransactionId.Trim().Length > 200 ||
                !CivilDate.TryParseExact(
                    request.StatementDate, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None,
                    out statementDate) ||
                !decimal.TryParse(
                    (request.Amount ?? string.Empty).Trim(),
                    NumberStyles.Number, CultureInfo.InvariantCulture,
                    out amount) ||
                amount.ToString("0.00", CultureInfo.InvariantCulture) !=
                    request.Amount.Trim())
                return Invalid(
                    "Provide a valid request reference, bank transaction ID, YYYY-MM-DD statement date, and decimal amount.");
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "Payment", "Create", societyId);
            if (!await Services.Authorization.IsAllowedAsync(
                    authorization, cancellationToken))
                return NotFoundWithAudit(
                    "ReconcileUPI", "InvoicePaymentRequest",
                    societyId, societyId);
            var parsed = new CreateUpiPaymentReconciliation(
                request.RequestReference.Trim(),
                request.BankTransactionId.Trim(), statementDate, amount);
            var result = await Services.Financial.ExecuteAsync(
                new FinancialSubmissionScope(
                    societyId, Actor, "UpiPaymentReconciliation",
                    Guid.NewGuid().ToString("N"),
                    Fingerprint(parsed), RequestAudit.TraceId(Request)),
                token => Services.Authorization.IsAllowedAsync(
                    authorization, token),
                async token =>
                {
                    var reconciliation = await Services.Payments.ReconcileUpiAsync(
                        Actor, RequestAudit.TraceId(Request), societyId,
                        parsed, token);
                    return new FinancialOutcome(
                        201, JsonConvert.SerializeObject(
                            reconciliation, JsonConfiguration.Create()));
                }, cancellationToken);
            if (result.Disposition == FinancialSubmissionDisposition.Committed &&
                result.Outcome != null && result.Outcome.JsonBody != null)
            {
                try
                {
                    var reconciliation =
                        JsonConvert.DeserializeObject<UpiPaymentReconciliationRecord>(
                            result.Outcome.JsonBody);
                    if (reconciliation != null)
                    {
                        var details = await Services.Payments.GetReceiptDetailAsync(
                            societyId, reconciliation.PaymentId,
                            CancellationToken.None);
                        var pdf = await Services.Payments.GetReceiptAsync(
                            societyId, reconciliation.PaymentId,
                            CancellationToken.None);
                        if (details != null && pdf != null)
                            await Services.FinancialNotifications.SendRecordedAsync(
                                societyId, details, pdf, CancellationToken.None);
                    }
                }
                catch (Exception)
                {
                    RequestAudit.Stage(
                        Request, "UpiPaymentNotification", "Notification",
                        AuditOutcome.Failed, societyId);
                }
            }
            return FinancialResponse(result);
        }

        [HttpGet]
        [Route("payments/{paymentId:guid}/receipt-details")]
        [Authorize]
        public async Task<HttpResponseMessage> ReceiptDetails(
            Guid societyId, Guid paymentId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Payment", "Read", paymentId, cancellationToken))
                return NotFoundWithAudit(
                    "ReadReceiptDetails", "PaymentReceipt",
                    societyId, paymentId);
            var details = await Services.Payments.GetReceiptDetailAsync(
                societyId, paymentId, cancellationToken);
            if (details == null)
                return NotFoundWithAudit(
                    "ReadReceiptDetails", "PaymentReceipt",
                    societyId, paymentId);
            AuditAllowed(
                "ReadReceiptDetails", "PaymentReceipt", societyId, paymentId);
            return Request.CreateResponse(HttpStatusCode.OK, details);
        }

        [HttpGet]
        [Route("payments/{paymentId:guid}/receipt")]
        [Authorize]
        public async Task<HttpResponseMessage> Receipt(
            Guid societyId, Guid paymentId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Payment", "Read", paymentId, cancellationToken))
                return NotFoundWithAudit(
                    "DownloadReceipt", "PaymentReceipt",
                    societyId, paymentId);
            var pdf = await Services.Payments.GetReceiptAsync(
                societyId, paymentId, cancellationToken);
            if (pdf == null)
                return NotFoundWithAudit(
                    "DownloadReceipt", "PaymentReceipt",
                    societyId, paymentId);
            AuditAllowed(
                "DownloadReceipt", "PaymentReceipt", societyId, paymentId);
            return File(pdf, "application/pdf",
                "receipt-" + paymentId.ToString("D") + ".pdf");
        }

        [HttpGet]
        [Route("flats/{flatId:guid}/balance")]
        [Authorize]
        public async Task<HttpResponseMessage> Balance(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "FlatBalance", "Read", flatId, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "FlatBalance", societyId, flatId);
            var balance = await Services.Payments.GetBalanceAsync(
                societyId, flatId, cancellationToken);
            if (balance == null)
                return NotFoundWithAudit(
                    "Read", "FlatBalance", societyId, flatId);
            AuditAllowed("Read", "FlatBalance", societyId, flatId);
            return Request.CreateResponse(HttpStatusCode.OK, balance);
        }

        [HttpPost]
        [Route("financial-adjustments")]
        [Authorize]
        public async Task<HttpResponseMessage> CreateAdjustment(
            Guid societyId, CreateAdjustmentRequest request,
            CancellationToken cancellationToken)
        {
            if (request == null || request.OriginalPaymentId == Guid.Empty ||
                string.IsNullOrWhiteSpace(request.SubmissionIdentifier) ||
                request.SubmissionIdentifier.Trim().Length > 200)
                return Invalid(
                    "Original payment and submission identifier are required.");
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "FinancialAdjustment", "Create", societyId);
            var result = await Services.Financial.ExecuteAsync(
                new FinancialSubmissionScope(
                    societyId, Actor, "FinancialAdjustment",
                    request.SubmissionIdentifier.Trim(),
                    Fingerprint(new
                    {
                        request.OriginalPaymentId,
                        request.Reason,
                        request.Replacement
                    }), RequestAudit.TraceId(Request)),
                token => Services.Authorization.IsAllowedAsync(
                    authorization, token),
                async token =>
                {
                    PaymentCorrection replacement = request.Replacement == null
                        ? null
                        : new PaymentCorrection(
                            request.Replacement.FlatId,
                            request.Replacement.Amount,
                            request.Replacement.PaymentDate,
                            request.Replacement.Mode,
                            request.Replacement.PayerReference,
                            request.Replacement.ExternalReference);
                    var adjustment = await Services.Payments.AdjustAsync(
                        Actor, RequestAudit.TraceId(Request), societyId,
                        new CreateFinancialAdjustment(
                            request.OriginalPaymentId, request.Reason,
                            replacement),
                        token);
                    return new FinancialOutcome(
                        201, JsonConvert.SerializeObject(
                            adjustment, JsonConfiguration.Create()));
                }, cancellationToken);
            return FinancialResponse(result);
        }

        [HttpGet]
        [Route("financial-adjustments")]
        [Authorize]
        public async Task<HttpResponseMessage> Adjustments(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "FinancialAdjustment", "Read", societyId);
            if (!await Services.Authorization.IsAllowedAsync(
                    authorization, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "FinancialAdjustment", societyId, societyId);
            var roles = await Services.Access.GetGrantedRolesAsync(
                authorization, cancellationToken);
            var result = await Services.Payments.ListAdjustmentsAsync(
                Actor, roles, societyId, page, pageSize, cancellationToken);
            AuditAllowed(
                "Read", "FinancialAdjustment", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        private static CreatePayment ParsePayment(RecordPaymentRequest request)
        {
            CivilDate paymentDate;
            decimal amount;
            if (request == null || request.FlatId == Guid.Empty ||
                !decimal.TryParse(
                    (request.Amount ?? string.Empty).Trim(), NumberStyles.Number,
                    CultureInfo.InvariantCulture, out amount) ||
                !CivilDate.TryParseExact(
                    request.PaymentDate, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None,
                    out paymentDate))
                throw new PaymentValidationException(
                    "Provide a valid flat, amount, and payment date.");
            return new PaymentWorkflows().ValidatePayment(new CreatePayment(
                request.FlatId, amount, paymentDate, request.Mode,
                request.PayerReference, request.ExternalReference));
        }

        private HttpResponseMessage FinancialResponse(
            FinancialSubmissionResult result)
        {
            if (result.Disposition == FinancialSubmissionDisposition.Conflict)
                return Request.CreateResponse(HttpStatusCode.Conflict, new
                {
                    title =
                        "The submission identifier was reused with different content."
                });
            if (result.Disposition == FinancialSubmissionDisposition.Denied)
                return new HttpResponseMessage(HttpStatusCode.NotFound)
                { RequestMessage = Request };
            return new HttpResponseMessage(
                (HttpStatusCode)result.Outcome.StatusCode)
            {
                RequestMessage = Request,
                Content = new StringContent(
                    result.Outcome.JsonBody, Encoding.UTF8, "application/json")
            };
        }

        private HttpResponseMessage File(
            byte[] content, string contentType, string fileName)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = Request,
                Content = new ByteArrayContent(content)
            };
            response.Content.Headers.ContentType =
                new MediaTypeHeaderValue(contentType);
            response.Content.Headers.ContentDisposition =
                new ContentDispositionHeaderValue("attachment")
                {
                    FileName = "\"" + fileName + "\""
                };
            return response;
        }

        private static string Fingerprint(object value)
        {
            var json = JsonConvert.SerializeObject(
                value, Formatting.None, JsonConfiguration.Create());
            using (var sha = SHA256.Create())
                return BitConverter.ToString(
                    sha.ComputeHash(Encoding.UTF8.GetBytes(json)))
                    .Replace("-", string.Empty);
        }
    }

    public sealed class RecordPaymentRequest
    {
        public Guid FlatId { get; set; }
        public string Amount { get; set; }
        public string PaymentDate { get; set; }
        public string Mode { get; set; }
        public string PayerReference { get; set; }
        public string ExternalReference { get; set; }
        public string SubmissionIdentifier { get; set; }
    }

    public sealed class ReconcileUpiPaymentRequest
    {
        public string RequestReference { get; set; }
        public string BankTransactionId { get; set; }
        public string StatementDate { get; set; }
        public string Amount { get; set; }
    }

    public sealed class CreateAdjustmentRequest
    {
        public Guid OriginalPaymentId { get; set; }
        public string Reason { get; set; }
        public PaymentCorrectionRequest Replacement { get; set; }
        public string SubmissionIdentifier { get; set; }
    }

    public sealed class PaymentCorrectionRequest
    {
        public Guid FlatId { get; set; }
        public string Amount { get; set; }
        public string PaymentDate { get; set; }
        public string Mode { get; set; }
        public string PayerReference { get; set; }
        public string ExternalReference { get; set; }
    }
}
