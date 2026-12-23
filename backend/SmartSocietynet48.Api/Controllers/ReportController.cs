using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using SmartSociety.Application.Reports;
using SmartSociety.Application.Security;
using SmartSocietynet48.Api.Auditing;

namespace SmartSocietynet48.Api.Controllers
{
    public sealed class ReportController : CompatibilityController
    {
        [HttpGet]
        [Route("api/v1/societies/{societyId:guid}/dashboard")]
        [Authorize]
        public async Task<HttpResponseMessage> Dashboard(
            Guid societyId, CancellationToken cancellationToken)
        {
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "Dashboard", "Read", societyId);
            if (!await Services.Authorization.IsAllowedAsync(
                    authorization, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Dashboard", societyId, societyId);
            var roles = await Services.Access.GetGrantedRolesAsync(
                authorization, cancellationToken);
            var result = await Services.Reports.GetAsync(
                Actor, roles, societyId, cancellationToken);
            AuditAllowed("Read", "Dashboard", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("api/v1/societies/{societyId:guid}/reports/{reportType}")]
        [Authorize]
        public async Task<HttpResponseMessage> Report(
            Guid societyId, string reportType, string from = null,
            string to = null, int page = 1, int pageSize = 20,
            int? financialYear = null, string sort = null,
            string direction = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "Report", "Read", societyId);
            if (!await Services.Authorization.IsAllowedAsync(
                    authorization, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Report", societyId, societyId);
            ReportFilter filter;
            try
            {
                filter = Filter(
                    reportType, from, to, page, pageSize, financialYear,
                    sort, direction);
            }
            catch (ReportValidationException exception)
            {
                return Invalid(exception.Message);
            }
            var roles = await Services.Access.GetGrantedRolesAsync(
                authorization, cancellationToken);
            var result = await Services.Reports.GetAsync(
                Actor, roles, societyId, filter, cancellationToken);
            AuditAllowed("Read", "Report", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("api/v1/societies/{societyId:guid}/reports/{reportType}/export")]
        [Authorize]
        public async Task<HttpResponseMessage> Export(
            Guid societyId, string reportType, string format,
            string from = null, string to = null, int page = 1,
            int pageSize = 20, int? financialYear = null,
            string sort = null, string direction = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            var authorization = new SocietyAuthorizationRequest(
                Actor, societyId, "Report", "Read", societyId);
            if (!await Services.Authorization.IsAllowedAsync(
                    authorization, cancellationToken))
                return NotFoundWithAudit(
                    "Export", "Report", societyId, societyId);
            var filter = Filter(
                reportType, from, to, page, pageSize, financialYear,
                sort, direction);
            var roles = await Services.Access.GetGrantedRolesAsync(
                authorization, cancellationToken);
            var result = await Services.Reports.ExportAsync(
                Actor, roles, societyId, filter, format, cancellationToken);
            AuditAllowed("Export", "Report", societyId, societyId);
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = Request,
                Content = new ByteArrayContent(result.Content)
            };
            response.Content.Headers.ContentType =
                new MediaTypeHeaderValue(result.ContentType);
            response.Content.Headers.ContentDisposition =
                new ContentDispositionHeaderValue("attachment")
                {
                    FileName = "\"" + result.FileName + "\""
                };
            return response;
        }

        [HttpGet]
        [Route("api/v1/societies/{societyId:guid}/notifications/email-failures")]
        [Authorize]
        public async Task<HttpResponseMessage> EmailFailures(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (!await IsAuthorizedAsync(
                    societyId, "NotificationDeliveryFailure", "Read", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Read", "NotificationDeliveryFailure",
                    societyId, societyId);
            var result = await Services.Notifications.ListEmailFailuresAsync(
                societyId, page, pageSize, cancellationToken);
            AuditAllowed(
                "Read", "NotificationDeliveryFailure", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("~/api/v1/me/notifications")]
        [Authorize]
        public async Task<HttpResponseMessage> MyNotifications(
            int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            var result = await Services.Notifications.ListForUserAsync(
                Actor, page, pageSize, cancellationToken);
            AuditAllowed("List", "Notification");
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPatch]
        [Route("~/api/v1/me/notifications/read")]
        [Authorize]
        public async Task<HttpResponseMessage> ReadAll(
            CancellationToken cancellationToken)
        {
            await Services.Notifications.MarkAllAsReadForUserAsync(
                Actor, cancellationToken);
            AuditAllowed("Update", "Notification");
            return new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
        }

        [HttpPatch]
        [Route("~/api/v1/me/notifications/{notificationId:guid}/read")]
        [Authorize]
        public async Task<HttpResponseMessage> ReadNotification(
            Guid notificationId, CancellationToken cancellationToken)
        {
            if (notificationId == Guid.Empty)
                return NotFoundWithAudit("Update", "Notification");
            var updated = await Services.Notifications.MarkAsReadForUserAsync(
                Actor, notificationId, cancellationToken);
            if (!updated)
                return NotFoundWithAudit("Update", "Notification");
            AuditAllowed("Update", "Notification");
            return new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
        }

        [HttpDelete]
        [Route("~/api/v1/me/notifications/{notificationId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> DeleteNotification(
            Guid notificationId, CancellationToken cancellationToken)
        {
            if (notificationId == Guid.Empty)
                return NotFoundWithAudit("Delete", "Notification");
            var deleted = await Services.Notifications.DeleteReadForUserAsync(
                Actor, notificationId, cancellationToken);
            if (!deleted)
                return NotFoundWithAudit("Delete", "Notification");
            AuditAllowed("Delete", "Notification");
            return new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
        }

        private static ReportFilter Filter(
            string reportType, string from, string to, int page, int pageSize,
            int? financialYear, string sort, string direction)
        {
            var normalized = (reportType ?? string.Empty).Trim().ToLowerInvariant();
            var defaultSort = normalized == "collection" ||
                              normalized == "payment-history"
                ? "paymentDate"
                : normalized == "dues"
                    ? "dueDate"
                    : normalized == "defaulters"
                        ? "outstanding"
                        : "flatIdentifier";
            CivilDate? fromDate = ParseDate(from, "from");
            CivilDate? toDate = ParseDate(to, "to");
            return new ReportFilter(
                normalized, fromDate, toDate, page, pageSize,
                (sort ?? defaultSort).Trim().ToLowerInvariant(),
                (direction ?? "desc").Trim().ToLowerInvariant(),
                financialYear);
        }

        private static CivilDate? ParseDate(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            CivilDate parsed;
            if (!CivilDate.TryParseExact(
                    value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsed))
                throw new ReportValidationException(
                    "The " + name + " date must use YYYY-MM-DD.");
            return parsed;
        }
    }
}
