using System;
using System.Diagnostics;
using System.Net.Http;
using System.Security.Claims;
using SmartSociety.Domain.Auditing;
using SmartSocietynet48.Api.Infrastructure;

namespace SmartSocietynet48.Api.Auditing
{
    public static class RequestAudit
    {
        public static string Actor(HttpRequestMessage request)
        {
            var principal = System.Threading.Thread.CurrentPrincipal as ClaimsPrincipal;
            return principal != null
                ? principal.FindFirst("sub")?.Value
                : null;
        }

        public static void Stage(
            HttpRequestMessage request, string action, string resource,
            AuditOutcome outcome, Guid? societyId = null, Guid? resourceId = null)
        {
            StageForActor(
                request, Actor(request), action, resource, outcome,
                societyId, resourceId);
        }

        public static void StageForActor(
            HttpRequestMessage request, string actorId, string action, string resource,
            AuditOutcome outcome, Guid? societyId = null, Guid? resourceId = null)
        {
            var services = RequestServices.From(request);
            services.Audit.Stage(new AuditEvent
            {
                Id = Guid.NewGuid(),
                ActorId = actorId,
                SocietyId = societyId,
                Action = action,
                ResourceType = resource,
                ResourceId = resourceId,
                Outcome = outcome,
                OccurredAt = services.Clock.UtcNow,
                TraceId = TraceId(request)
            });
        }

        public static void StageFailure(
            HttpRequestMessage request, Exception exception, string action)
        {
            if (exception is OperationCanceledException)
                return;
            var services = RequestServices.From(request);
            services.Audit.Stage(new AuditEvent
            {
                Id = Guid.NewGuid(),
                ActorId = Actor(request),
                Action = action,
                ResourceType = "Request",
                Outcome = AuditOutcome.Failed,
                OccurredAt = services.Clock.UtcNow,
                TraceId = TraceId(request)
            });
        }

        public static string TraceId(HttpRequestMessage request)
        {
            return "req-" + request.GetHashCode().ToString("X8");
        }
    }
}
