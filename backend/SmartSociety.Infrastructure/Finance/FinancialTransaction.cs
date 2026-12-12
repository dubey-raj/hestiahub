using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Domain.Auditing;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Finance;

public sealed record FinancialSubmissionScope(
    Guid SocietyId, string ActorId, string Operation, string SubmissionIdentifier, string RequestFingerprint,
    string? TraceId = null);

public sealed record FinancialOutcome(int StatusCode, string? JsonBody);

public enum FinancialSubmissionDisposition
{
    Committed,
    Replayed,
    Denied,
    Conflict
}

public sealed record FinancialSubmissionResult(FinancialSubmissionDisposition Disposition, FinancialOutcome? Outcome);

public sealed class FinancialTransaction(SocietyDbContext db, IAuditWriter audit, TimeProvider timeProvider)
{
    public async Task<FinancialSubmissionResult> ExecuteAsync(
        FinancialSubmissionScope scope,
        Func<CancellationToken, Task<bool>> authorize,
        Func<CancellationToken, Task<FinancialOutcome>> execute,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(authorize);
        ArgumentNullException.ThrowIfNull(execute);
        if (scope.SocietyId == Guid.Empty)
        {
            throw new ArgumentException("A society identifier is required.", nameof(scope));
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(scope.ActorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(scope.Operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(scope.SubmissionIdentifier);
        if (scope.RequestFingerprint is null || scope.RequestFingerprint.Length != 64 ||
            !scope.RequestFingerprint.All(Uri.IsHexDigit))
        {
            throw new ArgumentException("A SHA-256 request fingerprint is required.", nameof(scope));
        }
        if (scope.TraceId is not null && string.IsNullOrWhiteSpace(scope.TraceId))
        {
            throw new ArgumentException("A trace identifier must not be blank.", nameof(scope));
        }
        if (db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("The financial transaction requires a clean context.");
        }

        var fingerprint = scope.RequestFingerprint.ToUpperInvariant();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var authorized = await authorize(cancellationToken);
        if (db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("Authorization must not modify data.");
        }
        if (!authorized)
        {
            await RecordAudit(scope, AuditOutcome.Denied, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(FinancialSubmissionDisposition.Denied, null);
        }

        var id = Guid.NewGuid();
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "FinancialSubmissions"
                ("Id", "SocietyId", "ActorId", "Operation", "SubmissionIdentifier", "RequestFingerprint")
            VALUES ({id}, {scope.SocietyId}, {scope.ActorId}, {scope.Operation}, {scope.SubmissionIdentifier}, {fingerprint})
            ON CONFLICT ("SocietyId", "ActorId", "Operation", "SubmissionIdentifier") DO NOTHING
            """, cancellationToken);

        var submission = await db.FinancialSubmissions.SingleAsync(item =>
            item.SocietyId == scope.SocietyId && item.ActorId == scope.ActorId &&
            item.Operation == scope.Operation && item.SubmissionIdentifier == scope.SubmissionIdentifier,
            cancellationToken);
        authorized = await authorize(cancellationToken);
        if (db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("Authorization must not modify data.");
        }
        if (!authorized)
        {
            if (inserted == 1)
            {
                db.FinancialSubmissions.Remove(submission);
            }
            await RecordAudit(scope, AuditOutcome.Denied, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(FinancialSubmissionDisposition.Denied, null);
        }

        if (inserted == 0)
        {
            if (submission.RequestFingerprint != fingerprint)
            {
                await RecordAudit(scope, AuditOutcome.Denied, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new(FinancialSubmissionDisposition.Conflict, null);
            }

            if (submission.OutcomeStatusCode is null)
            {
                throw new InvalidOperationException("The committed financial submission has no outcome.");
            }

            await RecordAudit(scope, AuditOutcome.Allowed, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(FinancialSubmissionDisposition.Replayed,
                new FinancialOutcome(submission.OutcomeStatusCode.Value, submission.OutcomeBody));
        }

        var outcome = await execute(cancellationToken);
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.StatusCode is < 200 or >= 300 ||
            (outcome.StatusCode == 204 && outcome.JsonBody is not null) ||
            (outcome.StatusCode != 204 && outcome.JsonBody is null))
        {
            throw new InvalidOperationException("A successful financial outcome must contain a valid response.");
        }
        if (outcome.JsonBody is not null)
        {
            using var json = JsonDocument.Parse(outcome.JsonBody);
        }

        submission.OutcomeStatusCode = outcome.StatusCode;
        submission.OutcomeBody = outcome.JsonBody;
        await RecordAudit(scope, AuditOutcome.Succeeded, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(FinancialSubmissionDisposition.Committed, outcome);
    }

    private async Task RecordAudit(FinancialSubmissionScope scope, AuditOutcome outcome, CancellationToken cancellationToken)
    {
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(),
            SocietyId = scope.SocietyId,
            ActorId = scope.ActorId,
            Action = scope.Operation,
            ResourceType = "FinancialSubmission",
            ResourceId = scope.SocietyId,
            OccurredAt = timeProvider.GetUtcNow(),
            Outcome = outcome,
            TraceId = scope.TraceId
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
