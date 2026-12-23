using System.Text.Json;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Auditing;

namespace SmartSociety.Application.Finance;

public sealed record FinancialSubmissionScope(
    Guid SocietyId,
    string ActorId,
    string Operation,
    string SubmissionIdentifier,
    string RequestFingerprint,
    string? TraceId = null);

public sealed record FinancialOutcome(int StatusCode, string? JsonBody);

public enum FinancialSubmissionDisposition
{
    Committed,
    Replayed,
    Denied,
    Conflict
}

public sealed record FinancialSubmissionResult(
    FinancialSubmissionDisposition Disposition,
    FinancialOutcome? Outcome);

public delegate Task<bool> FinancialAuthorizationCallback(CancellationToken cancellationToken);

public delegate Task<FinancialOutcome> FinancialMutationCallback(CancellationToken cancellationToken);

public interface IFinancialTransaction
{
    Task<FinancialSubmissionResult> ExecuteAsync(
        FinancialSubmissionScope scope,
        FinancialAuthorizationCallback authorize,
        FinancialMutationCallback execute,
        CancellationToken cancellationToken);
}

public sealed record FinancialSubmissionRecord(
    Guid Id,
    string RequestFingerprint,
    int? OutcomeStatusCode,
    string? OutcomeBody);

public interface IFinancialTransactionStore : IUnitOfWork
{
    Task<bool> InsertAsync(
        FinancialSubmissionScope scope,
        string normalizedFingerprint,
        CancellationToken cancellationToken);

    Task<FinancialSubmissionRecord> FindAsync(
        FinancialSubmissionScope scope,
        CancellationToken cancellationToken);

    void Remove(Guid submissionId);

    void SetOutcome(
        Guid submissionId,
        FinancialOutcome outcome);

    Task SaveAsync(CancellationToken cancellationToken);
}

public sealed class FinancialTransactionWorkflow(
    IFinancialTransactionStore store,
    SmartSociety.Application.Auditing.IAuditWriter audit,
    IClock clock) : IFinancialTransaction
{
    public async Task<FinancialSubmissionResult> ExecuteAsync(
        FinancialSubmissionScope scope,
        FinancialAuthorizationCallback authorize,
        FinancialMutationCallback execute,
        CancellationToken cancellationToken)
    {
        Validate(scope, authorize, execute);
        if (store.HasPendingWrites)
        {
            throw new InvalidOperationException(
                "The financial transaction requires a clean context.");
        }

        var fingerprint = scope.RequestFingerprint.ToUpperInvariant();
        await store.BeginAsync(cancellationToken);
        try
        {
            var authorized = await authorize(cancellationToken);
            EnsureAuthorizationWasReadOnly();
            if (!authorized)
            {
                await RecordAuditAsync(
                    scope, AuditOutcome.Denied, cancellationToken);
                await store.CommitAsync(cancellationToken);
                return new FinancialSubmissionResult(
                    FinancialSubmissionDisposition.Denied, null);
            }

            var inserted = await store.InsertAsync(
                scope, fingerprint, cancellationToken);
            var submission = await store.FindAsync(scope, cancellationToken);
            authorized = await authorize(cancellationToken);
            EnsureAuthorizationWasReadOnly();
            if (!authorized)
            {
                if (inserted)
                {
                    store.Remove(submission.Id);
                }
                await RecordAuditAsync(
                    scope, AuditOutcome.Denied, cancellationToken);
                await store.CommitAsync(cancellationToken);
                return new FinancialSubmissionResult(
                    FinancialSubmissionDisposition.Denied, null);
            }

            if (!inserted)
            {
                if (!string.Equals(
                        submission.RequestFingerprint,
                        fingerprint,
                        StringComparison.Ordinal))
                {
                    await RecordAuditAsync(
                        scope, AuditOutcome.Denied, cancellationToken);
                    await store.CommitAsync(cancellationToken);
                    return new FinancialSubmissionResult(
                        FinancialSubmissionDisposition.Conflict, null);
                }

                if (submission.OutcomeStatusCode is null)
                {
                    throw new InvalidOperationException(
                        "The committed financial submission has no outcome.");
                }

                await RecordAuditAsync(
                    scope, AuditOutcome.Allowed, cancellationToken);
                await store.CommitAsync(cancellationToken);
                return new FinancialSubmissionResult(
                    FinancialSubmissionDisposition.Replayed,
                    new FinancialOutcome(
                        submission.OutcomeStatusCode.Value,
                        submission.OutcomeBody));
            }

            var outcome = await execute(cancellationToken);
            ValidateOutcome(outcome);
            store.SetOutcome(submission.Id, outcome);
            await RecordAuditAsync(
                scope, AuditOutcome.Succeeded, cancellationToken);
            await store.CommitAsync(cancellationToken);
            return new FinancialSubmissionResult(
                FinancialSubmissionDisposition.Committed, outcome);
        }
        catch
        {
            await store.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private void EnsureAuthorizationWasReadOnly()
    {
        if (store.HasPendingWrites)
        {
            throw new InvalidOperationException(
                "Authorization must not modify data.");
        }
    }

    private async Task RecordAuditAsync(
        FinancialSubmissionScope scope,
        AuditOutcome outcome,
        CancellationToken cancellationToken)
    {
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(),
            SocietyId = scope.SocietyId,
            ActorId = scope.ActorId,
            Action = scope.Operation,
            ResourceType = "FinancialSubmission",
            ResourceId = scope.SocietyId,
            OccurredAt = clock.UtcNow,
            Outcome = outcome,
            TraceId = scope.TraceId
        });
        await store.SaveAsync(cancellationToken);
    }

    private static void Validate(
        FinancialSubmissionScope scope,
        FinancialAuthorizationCallback authorize,
        FinancialMutationCallback execute)
    {
        if (scope is null)
        {
            throw new ArgumentNullException(nameof(scope));
        }
        if (authorize is null)
        {
            throw new ArgumentNullException(nameof(authorize));
        }
        if (execute is null)
        {
            throw new ArgumentNullException(nameof(execute));
        }
        if (scope.SocietyId == Guid.Empty)
        {
            throw new ArgumentException(
                "A society identifier is required.", nameof(scope));
        }
        if (string.IsNullOrWhiteSpace(scope.ActorId))
        {
            throw new ArgumentException(
                "An actor identifier is required.", nameof(scope));
        }
        if (string.IsNullOrWhiteSpace(scope.Operation))
        {
            throw new ArgumentException(
                "An operation is required.", nameof(scope));
        }
        if (string.IsNullOrWhiteSpace(scope.SubmissionIdentifier))
        {
            throw new ArgumentException(
                "A submission identifier is required.", nameof(scope));
        }
        if (scope.RequestFingerprint is null ||
            scope.RequestFingerprint.Length != 64 ||
            !scope.RequestFingerprint.All(Uri.IsHexDigit))
        {
            throw new ArgumentException(
                "A SHA-256 request fingerprint is required.",
                nameof(scope));
        }
        if (scope.TraceId is not null &&
            string.IsNullOrWhiteSpace(scope.TraceId))
        {
            throw new ArgumentException(
                "A trace identifier must not be blank.",
                nameof(scope));
        }
    }

    private static void ValidateOutcome(FinancialOutcome outcome)
    {
        if (outcome is null)
        {
            throw new ArgumentNullException(nameof(outcome));
        }
        if (outcome.StatusCode is < 200 or >= 300 ||
            (outcome.StatusCode == 204 && outcome.JsonBody is not null) ||
            (outcome.StatusCode != 204 && outcome.JsonBody is null))
        {
            throw new InvalidOperationException(
                "A successful financial outcome must contain a valid response.");
        }
        if (outcome.JsonBody is not null)
        {
            using var json = JsonDocument.Parse(outcome.JsonBody);
        }
    }
}
