using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using Newtonsoft.Json;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSocietynet48.Api.Auditing;
using SmartSocietynet48.Api.Serialization;

namespace SmartSocietynet48.Api.Controllers
{
    [RoutePrefix("api/v1/societies/{societyId:guid}")]
    public sealed class BillingController : CompatibilityController
    {
        [HttpGet]
        [Route("charge-rules")]
        [Authorize]
        public Task<HttpResponseMessage> ChargeRules(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return ReadAsync(
                societyId, "ChargeRule", societyId,
                () => Services.Billing.ListChargeRulesAsync(
                    societyId, page, pageSize, cancellationToken),
                cancellationToken);
        }

        [HttpPost]
        [Route("charge-rules")]
        [Authorize]
        public async Task<HttpResponseMessage> CreateChargeRule(
            Guid societyId, CreateChargeRuleRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "ChargeRule", "Create", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Create", "ChargeRule", societyId, societyId);
            decimal rate;
            decimal taxRate;
            if (!Money(request.Rate, out rate) ||
                !Money(request.TaxRate, out taxRate))
                return Invalid("Rate and tax rate must be decimal values.");
            var created = await Services.Billing.CreateChargeRuleAsync(
                Actor, RequestAudit.TraceId(Request), societyId,
                new CreateChargeRule(
                    request.Name, request.Category, request.Basis, rate, taxRate,
                    request.EffectiveFrom, request.EffectiveUntil, request.FlatId,
                    request.InvoiceGroup ?? "Maintenance",
                    request.Applicability ?? "All",
                    request.QuantitySource ?? (
                        string.Equals(
                            request.Basis, "Area",
                            StringComparison.OrdinalIgnoreCase)
                            ? "FlatArea"
                            : "Fixed")),
                cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/charge-rules", created);
        }

        [HttpGet]
        [Route("billing-cycles")]
        [Authorize]
        public Task<HttpResponseMessage> BillingCycles(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return ReadAsync(
                societyId, "BillingCycle", societyId,
                () => Services.Billing.ListBillingCyclesAsync(
                    societyId, page, pageSize, cancellationToken),
                cancellationToken);
        }

        [HttpPost]
        [Route("billing-cycles")]
        [Authorize]
        public async Task<HttpResponseMessage> CreateBillingCycle(
            Guid societyId, CreateBillingCycleRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "BillingCycle", "Create", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Create", "BillingCycle", societyId, societyId);
            var created = await Services.Billing.CreateBillingCycleAsync(
                Actor, RequestAudit.TraceId(Request), societyId,
                new CreateBillingCycle(
                    request.Name, request.StartDate, request.EndDate,
                    request.DueDate),
                cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/billing-cycles", created);
        }

        [HttpGet]
        [Route("penalty-policy")]
        [Authorize]
        public async Task<HttpResponseMessage> PenaltyPolicy(
            Guid societyId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "ChargeRule", "Read", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Read", "PenaltyPolicy", societyId, societyId);
            var policy = await Services.Billing.GetPolicyAsync(
                societyId, cancellationToken);
            AuditAllowed("Read", "PenaltyPolicy", societyId, societyId);
            return policy == null
                ? new HttpResponseMessage(HttpStatusCode.NoContent)
                { RequestMessage = Request }
                : Request.CreateResponse(HttpStatusCode.OK, policy);
        }

        [HttpPut]
        [Route("penalty-policy")]
        [Authorize]
        public async Task<HttpResponseMessage> SetPenaltyPolicy(
            Guid societyId, UpsertPenaltyPolicyRequest request,
            CancellationToken cancellationToken)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.SubmissionIdentifier) ||
                request.SubmissionIdentifier.Trim().Length > 200)
                return Invalid("Submission identifier is required.");
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "ChargeRule", "Create", societyId);
            var scope = new FinancialSubmissionScope(
                societyId, Actor, "PenaltyPolicyUpdate",
                request.SubmissionIdentifier.Trim(),
                Fingerprint(new
                {
                    request.MonthlyAmount,
                    request.TaxRate,
                    request.EffectiveFrom
                }), RequestAudit.TraceId(Request));
            var result = await Services.Financial.ExecuteAsync(
                scope,
                token => Services.Authorization.IsAllowedAsync(
                    authorization, token),
                async token =>
                {
                    var policy = await Services.Billing.SetPolicyAsync(
                        Actor, RequestAudit.TraceId(Request), societyId,
                        new UpsertPenaltyPolicy(
                            request.MonthlyAmount, request.TaxRate,
                            request.EffectiveFrom),
                        token);
                    return new FinancialOutcome(
                        200, JsonConvert.SerializeObject(
                            policy, JsonConfiguration.Create()));
                }, cancellationToken);
            return FinancialResponse(result);
        }

        [HttpPost]
        [Route("invoices/generate")]
        [Authorize]
        public async Task<HttpResponseMessage> GenerateInvoices(
            Guid societyId, GenerateInvoicesRequest request,
            CancellationToken cancellationToken)
        {
            if (request == null || request.CycleId == Guid.Empty ||
                string.IsNullOrWhiteSpace(request.SubmissionIdentifier) ||
                request.SubmissionIdentifier.Trim().Length > 200 ||
                request.FlatIds == null ||
                request.FlatIds.Count == 0 || request.FlatIds.Count > 100 ||
                request.FlatIds.Any(id => id == Guid.Empty))
                return Invalid(
                    "Provide a cycle, invoice group, submission identifier, and between 1 and 100 valid flat identifiers.");
            var invoiceGroup = string.IsNullOrWhiteSpace(request.InvoiceGroup)
                ? "Maintenance"
                : request.InvoiceGroup.Trim();
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "Invoice", "Create", societyId);
            var result = await Services.Financial.ExecuteAsync(
                new FinancialSubmissionScope(
                    societyId, Actor, "InvoiceGenerate",
                    request.SubmissionIdentifier.Trim(),
                    Fingerprint(new
                    {
                        request.CycleId,
                        InvoiceGroup = invoiceGroup,
                        FlatIds = request.FlatIds.OrderBy(id => id).ToArray()
                    }),
                    RequestAudit.TraceId(Request)),
                token => Services.Authorization.IsAllowedAsync(
                    authorization, token),
                async token =>
                {
                    var generated = await Services.Billing.GenerateAsync(
                        Actor, RequestAudit.TraceId(Request), societyId,
                        request.CycleId, invoiceGroup, request.FlatIds, token);
                    return new FinancialOutcome(
                        200, JsonConvert.SerializeObject(
                            generated, JsonConfiguration.Create()));
                }, cancellationToken);
            if (result.Disposition == FinancialSubmissionDisposition.Committed &&
                result.Outcome != null && result.Outcome.JsonBody != null)
            {
                try
                {
                    var generated =
                        JsonConvert.DeserializeObject<InvoiceGenerationResult>(
                            result.Outcome.JsonBody);
                    if (generated != null)
                        foreach (var item in generated.Items.Where(value =>
                            value.Status == "Created" && value.InvoiceId.HasValue))
                        {
                            var detail = await Services.Billing.GetInvoiceAsync(
                                societyId, item.InvoiceId.Value,
                                CancellationToken.None);
                            var pdf = await Services.Billing.GetInvoicePdfAsync(
                                societyId, item.InvoiceId.Value,
                                CancellationToken.None);
                            if (detail != null && pdf != null)
                                await Services.FinancialNotifications.SendIssuedAsync(
                                    societyId, detail, pdf, CancellationToken.None);
                        }
                }
                catch (Exception)
                {
                    RequestAudit.Stage(
                        Request, "InvoiceNotification", "Notification",
                        AuditOutcome.Failed, societyId);
                }
            }
            return FinancialResponse(result);
        }

        [HttpGet]
        [Route("invoices")]
        [Authorize]
        public async Task<HttpResponseMessage> Invoices(
            Guid societyId, Guid? cycleId = null, Guid? flatId = null,
            string invoiceGroup = null, int? issueMonth = null,
            int? issueYear = null, string fromDate = null, string status = null,
            int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "Invoice", "Read", societyId);
            if (!await Services.Authorization.IsAllowedAsync(
                    authorization, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Invoice", societyId, societyId);
            var parsedDate = DefaultFromDate();
            if (!string.IsNullOrWhiteSpace(fromDate) &&
                !CivilDate.TryParseExact(
                    fromDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsedDate))
                return Invalid("The from date must use YYYY-MM-DD.");
            if (cycleId.HasValue || flatId.HasValue ||
                !string.IsNullOrWhiteSpace(invoiceGroup) ||
                issueMonth.HasValue || issueYear.HasValue)
                parsedDate = CivilDate.MinValue;
            var roles = await Services.Access.GetGrantedRolesAsync(
                authorization, cancellationToken);
            var result = await Services.Billing.ListInvoicesAsync(
                Actor, roles, societyId,
                new InvoiceListFilter(
                    cycleId, flatId, invoiceGroup, issueMonth, issueYear,
                    parsedDate, status, page, pageSize),
                cancellationToken);
            AuditAllowed("Read", "Invoice", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("invoices/{invoiceId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> Invoice(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Invoice", "Read", invoiceId, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Invoice", societyId, invoiceId);
            var result = await Services.Billing.GetInvoiceAsync(
                societyId, invoiceId, cancellationToken);
            if (result == null)
                return NotFoundWithAudit(
                    "Read", "Invoice", societyId, invoiceId);
            AuditAllowed("Read", "Invoice", societyId, invoiceId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPut]
        [Route("invoices/{invoiceId:guid}/upi-payment-request")]
        [Authorize]
        public async Task<HttpResponseMessage> UpiPaymentRequest(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Invoice", "Read", invoiceId, cancellationToken))
                return NotFoundWithAudit(
                    "ReadUpiPaymentRequest", "InvoicePaymentRequest",
                    societyId, invoiceId);
            var invoice = await Services.Billing.GetInvoiceAsync(
                societyId, invoiceId, cancellationToken);
            if (invoice == null)
                return NotFoundWithAudit(
                    "ReadUpiPaymentRequest", "InvoicePaymentRequest",
                    societyId, invoiceId);
            var result = await Services.Billing.EnsureCurrentAsync(
                societyId, invoice, cancellationToken);
            if (result.Reason == "invoice-not-payable")
                return Request.CreateResponse(
                    HttpStatusCode.Conflict,
                    new { title = "The invoice is not payable." });
            AuditAllowed(
                "ReadUpiPaymentRequest", "InvoicePaymentRequest",
                societyId, invoiceId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("invoices/{invoiceId:guid}/pdf")]
        [Authorize]
        public async Task<HttpResponseMessage> InvoicePdf(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Invoice", "Read", invoiceId, cancellationToken))
                return NotFoundWithAudit(
                    "DownloadPdf", "InvoicePdf", societyId, invoiceId);
            var bytes = await Services.Billing.GetInvoicePdfAsync(
                societyId, invoiceId, cancellationToken);
            if (bytes == null)
                return NotFoundWithAudit(
                    "DownloadPdf", "InvoicePdf", societyId, invoiceId);
            AuditAllowed("DownloadPdf", "InvoicePdf", societyId, invoiceId);
            return File(bytes, "application/pdf",
                "invoice-" + invoiceId.ToString("D") + ".pdf");
        }

        private async Task<HttpResponseMessage> ReadAsync<T>(
            Guid societyId, string resource, Guid resourceId,
            Func<Task<T>> operation, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, resource, "Read", resourceId, cancellationToken))
                return NotFoundWithAudit(
                    "Read", resource, societyId, resourceId);
            var result = await operation();
            AuditAllowed("Read", resource, societyId, resourceId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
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

        private static bool Money(string text, out decimal value)
        {
            return decimal.TryParse(
                (text ?? string.Empty).Trim(), NumberStyles.Number,
                CultureInfo.InvariantCulture, out value);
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

        private CivilDate DefaultFromDate()
        {
            var today = Services.Clock.IndiaToday();
            return today.AddDays(-30);
        }
    }

    public sealed class CreateChargeRuleRequest
    {
        public string Name { get; set; }
        public string Category { get; set; }
        public string Basis { get; set; }
        public string Rate { get; set; }
        public string TaxRate { get; set; }
        public CivilDate EffectiveFrom { get; set; }
        public CivilDate? EffectiveUntil { get; set; }
        public Guid? FlatId { get; set; }
        public string InvoiceGroup { get; set; }
        public string Applicability { get; set; }
        public string QuantitySource { get; set; }
    }

    public sealed class CreateBillingCycleRequest
    {
        public string Name { get; set; }
        public CivilDate StartDate { get; set; }
        public CivilDate EndDate { get; set; }
        public CivilDate DueDate { get; set; }
    }

    public sealed class UpsertPenaltyPolicyRequest
    {
        public decimal MonthlyAmount { get; set; }
        public decimal TaxRate { get; set; }
        public CivilDate EffectiveFrom { get; set; }
        public string SubmissionIdentifier { get; set; }
    }

    public sealed class GenerateInvoicesRequest
    {
        public Guid CycleId { get; set; }
        public string InvoiceGroup { get; set; }
        public IReadOnlyList<Guid> FlatIds { get; set; }
        public string SubmissionIdentifier { get; set; }
    }
}
