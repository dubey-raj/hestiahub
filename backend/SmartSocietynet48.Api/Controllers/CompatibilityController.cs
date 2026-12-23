using System;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Auditing;
using SmartSocietynet48.Api.Auditing;
using SmartSocietynet48.Api.Filters;
using SmartSocietynet48.Api.Infrastructure;

namespace SmartSocietynet48.Api.Controllers
{
    public abstract class CompatibilityController : ApiController
    {
        protected RequestServices Services
        {
            get { return RequestServices.From(Request); }
        }

        protected string Actor
        {
            get
            {
                var actor = ActorOrDefault;
                if (string.IsNullOrWhiteSpace(actor))
                    throw new InvalidOperationException(
                        "An authenticated actor is required.");
                return actor;
            }
        }

        protected string ActorOrDefault
        {
            get
            {
                var principal = Thread.CurrentPrincipal as ClaimsPrincipal;
                return principal == null ? null :
                    principal.FindFirst("sub")?.Value;
            }
        }

        protected bool IsAnonymous
        {
            get { return string.IsNullOrWhiteSpace(ActorOrDefault); }
        }

        protected Task<bool> IsAuthorizedAsync(
            Guid societyId, string resource, string action, Guid resourceId,
            CancellationToken cancellationToken)
        {
            return Services.Authorization.IsAllowedAsync(
                new SocietyAuthorizationRequest(
                    Actor, societyId, resource, action, resourceId),
                cancellationToken);
        }

        protected HttpResponseMessage NotFoundWithAudit(
            string action, string resource, Guid? societyId = null,
            Guid? resourceId = null)
        {
            RequestAudit.Stage(
                Request, action, resource, AuditOutcome.Denied,
                societyId, resourceId);
            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                RequestMessage = Request
            };
        }

        protected HttpResponseMessage Forbidden()
        {
            return new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                RequestMessage = Request
            };
        }

        protected HttpResponseMessage Invalid(string detail)
        {
            RequestAudit.Stage(
                Request, "Validate", "Request", AuditOutcome.Denied);
            return Request.CreateResponse(
                HttpStatusCode.BadRequest,
                new
                {
                    type = "about:blank",
                    title = "Invalid request.",
                    status = 400,
                    detail,
                    traceId = RequestAudit.TraceId(Request)
                });
        }

        protected void AuditAllowed(
            string action, string resource, Guid? societyId = null,
            Guid? resourceId = null)
        {
            RequestAudit.Stage(
                Request, action, resource, AuditOutcome.Allowed,
                societyId, resourceId);
        }

        protected void AuditSucceeded(
            string action, string resource, Guid? societyId = null,
            Guid? resourceId = null)
        {
            RequestAudit.Stage(
                Request, action, resource, AuditOutcome.Succeeded,
                societyId, resourceId);
        }

        protected HttpResponseMessage Created(string location, object value)
        {
            var response = Request.CreateResponse(HttpStatusCode.Created, value);
            if (!string.IsNullOrWhiteSpace(location))
                response.Headers.Location = new Uri(location, UriKind.Relative);
            return response;
        }
    }
}
