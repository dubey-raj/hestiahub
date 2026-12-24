using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SmartSociety.Application.Finance;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Finance;

public sealed class FinancialTransaction(
    FinancialTransactionWorkflow workflow) : IFinancialTransaction
{
    public Task<FinancialSubmissionResult> ExecuteAsync(
        FinancialSubmissionScope scope,
        FinancialAuthorizationCallback authorize,
        FinancialMutationCallback execute,
        CancellationToken cancellationToken) =>
        workflow.ExecuteAsync(
            scope, authorize, execute, cancellationToken);
}

public sealed class EfFinancialTransactionStore(SocietyDbContext db)
    : IFinancialTransactionStore
{
    private IDbContextTransaction? _transaction;

    public bool HasPendingWrites => db.ChangeTracker.HasChanges();

    public async Task BeginAsync(CancellationToken cancellationToken)
    {
        if (_transaction is not null)
        {
            throw new InvalidOperationException(
                "A financial transaction is already active.");
        }
        _transaction = await db.Database.BeginTransactionAsync(
            cancellationToken);
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        if (_transaction is null)
        {
            throw new InvalidOperationException(
                "No financial transaction is active.");
        }
        await _transaction.CommitAsync(cancellationToken);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    public async Task RollbackAsync(CancellationToken cancellationToken)
    {
        if (_transaction is null)
        {
            db.ChangeTracker.Clear();
            return;
        }
        try
        {
            await _transaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            await _transaction.DisposeAsync();
            _transaction = null;
            db.ChangeTracker.Clear();
        }
    }

    public async Task<bool> InsertAsync(
        FinancialSubmissionScope scope,
        string normalizedFingerprint,
        CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var actorId = Guid.Parse(scope.ActorId);
        return await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "FinancialSubmissions"
                ("Id", "SocietyId", "ActorId", "Operation", "SubmissionIdentifier", "RequestFingerprint")
            SELECT {id}, {scope.SocietyId}, {actorId}, {scope.Operation}, {scope.SubmissionIdentifier}, {normalizedFingerprint}
            WHERE NOT EXISTS (
                SELECT 1 FROM "FinancialSubmissions" WITH (UPDLOCK, HOLDLOCK)
                WHERE "SocietyId" = {scope.SocietyId}
                  AND "ActorId" = {actorId}
                  AND "Operation" = {scope.Operation}
                  AND DATALENGTH("Operation") = DATALENGTH({scope.Operation})
                  AND "SubmissionIdentifier" = {scope.SubmissionIdentifier}
                  AND DATALENGTH("SubmissionIdentifier") = DATALENGTH({scope.SubmissionIdentifier}))
            """, cancellationToken) == 1;
    }

    public async Task<FinancialSubmissionRecord> FindAsync(
        FinancialSubmissionScope scope,
        CancellationToken cancellationToken)
    {
        var submission = await db.FinancialSubmissions.SingleAsync(item =>
            item.SocietyId == scope.SocietyId &&
            item.ActorId == scope.ActorId &&
            item.Operation == scope.Operation &&
            EF.Functions.DataLength(item.Operation) == EF.Functions.DataLength(scope.Operation) &&
            item.SubmissionIdentifier == scope.SubmissionIdentifier &&
            EF.Functions.DataLength(item.SubmissionIdentifier) ==
                EF.Functions.DataLength(scope.SubmissionIdentifier),
            cancellationToken);
        return new FinancialSubmissionRecord(
            submission.Id,
            submission.RequestFingerprint,
            submission.OutcomeStatusCode,
            submission.OutcomeBody);
    }

    public void Remove(Guid submissionId)
    {
        var submission = db.FinancialSubmissions.Local.SingleOrDefault(
            item => item.Id == submissionId);
        if (submission is null)
        {
            throw new InvalidOperationException(
                "The financial submission is not tracked.");
        }
        db.FinancialSubmissions.Remove(submission);
    }

    public void SetOutcome(
        Guid submissionId,
        FinancialOutcome outcome)
    {
        var submission = db.FinancialSubmissions.Local.SingleOrDefault(
            item => item.Id == submissionId);
        if (submission is null)
        {
            throw new InvalidOperationException(
                "The financial submission is not tracked.");
        }
        submission.OutcomeStatusCode = outcome.StatusCode;
        submission.OutcomeBody = outcome.JsonBody;
    }

    public Task SaveAsync(CancellationToken cancellationToken) =>
        db.SaveChangesAsync(cancellationToken);
}
