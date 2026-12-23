using SmartSociety.Application.Auditing;
using SmartSociety.Domain.Auditing;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Api.Auth;

public static class AccessAudit
{
    private static readonly object RecordedKey = new();
    private static readonly object RateLimitPassedKey = new();

    public static void MarkRateLimitPassed(HttpContext context) => context.Items[RateLimitPassedKey] = true;

    public static void MarkRecorded(HttpContext context) => context.Items[RecordedKey] = true;

    public static AccessAuditMetadata? GetPendingRejectedRequest(HttpContext context) =>
        context.Items.ContainsKey(RateLimitPassedKey) && !context.Items.ContainsKey(RecordedKey)
            ? context.GetEndpoint()?.Metadata.GetMetadata<AccessAuditMetadata>()
            : null;

    public static void Stage(
        IAuditWriter writer, HttpContext context, string? actorId, string action,
        string resourceType, AuditOutcome outcome, Guid? societyId = null, Guid? resourceId = null)
    {
        writer.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            SocietyId = societyId,
            Action = action,
            ResourceType = resourceType,
            ResourceId = resourceId,
            OccurredAt = DateTimeOffset.UtcNow,
            Outcome = outcome,
            TraceId = context.TraceIdentifier
        });
    }

    public static async Task RecordAsync(
        HttpContext context, string? actorId, string action, string resourceType,
        AuditOutcome outcome, Guid? societyId = null, Guid? resourceId = null)
    {
        var writer = context.RequestServices.GetRequiredService<IAuditWriter>();
        var db = context.RequestServices.GetRequiredService<SocietyDbContext>();
        Stage(writer, context, actorId, action, resourceType, outcome, societyId, resourceId);
        await db.SaveChangesAsync(context.RequestAborted);
        MarkRecorded(context);
    }
}

public sealed record AccessAuditMetadata(string Action, string ResourceType);
