using System;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Finance;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Finance
{
    public sealed class FinancialTransactionAdapter :
        IFinancialTransactionStore, IFinancialTransaction
    {
        private readonly DatabaseScope _database;
        private FinancialTransactionWorkflow _workflow;
        private bool _removePending;
        private Guid _pendingId;
        private FinancialOutcome _pendingOutcome;

        public FinancialTransactionAdapter(DatabaseScope database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public bool HasPendingWrites
        {
            get
            {
                return _database.HasPendingWrites ||
                    _removePending || _pendingOutcome != null;
            }
        }

        public void SetWorkflow(FinancialTransactionWorkflow workflow)
        {
            _workflow = workflow ?? throw new ArgumentNullException(nameof(workflow));
        }

        public Task<FinancialSubmissionResult> ExecuteAsync(
            FinancialSubmissionScope scope,
            FinancialAuthorizationCallback authorize,
            FinancialMutationCallback execute,
            CancellationToken cancellationToken)
        {
            if (_workflow == null)
                throw new InvalidOperationException(
                    "The financial workflow has not been configured.");
            return _workflow.ExecuteAsync(
                scope, authorize, execute, cancellationToken);
        }

        public Task BeginAsync(CancellationToken cancellationToken)
        {
            if (_removePending || _pendingOutcome != null)
                throw new InvalidOperationException(
                    "A previous financial unit of work is incomplete.");
            return _database.BeginAsync(cancellationToken);
        }

        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            await SaveAsync(cancellationToken);
            await _database.CommitAsync(cancellationToken);
            Reset();
        }

        public async Task RollbackAsync(CancellationToken cancellationToken)
        {
            await _database.RollbackAsync(cancellationToken);
            Reset();
        }

        public async Task<bool> InsertAsync(
            FinancialSubmissionScope scope, string normalizedFingerprint,
            CancellationToken cancellationToken)
        {
            var id = Guid.NewGuid();
            var inserted = await _database.ExecuteAsync(
                @"INSERT INTO ""FinancialSubmissions""
                  (""Id"", ""SocietyId"", ""ActorId"", ""Operation"",
                   ""SubmissionIdentifier"", ""RequestFingerprint"")
                  SELECT @Id, @SocietyId, @ActorId, @Operation,
                         @SubmissionIdentifier, @RequestFingerprint
                  WHERE NOT EXISTS (
                      SELECT 1 FROM ""FinancialSubmissions"" WITH (UPDLOCK, HOLDLOCK)
                      WHERE ""SocietyId"" = @SocietyId AND ""ActorId"" = @ActorId
                        AND ""Operation"" = @Operation
                        AND DATALENGTH(""Operation"") = DATALENGTH(@Operation)
                        AND ""SubmissionIdentifier"" = @SubmissionIdentifier
                        AND DATALENGTH(""SubmissionIdentifier"") = DATALENGTH(@SubmissionIdentifier))",
                new
                {
                    Id = id,
                    scope.SocietyId,
                    ActorId = Guid.Parse(scope.ActorId),
                    scope.Operation,
                    scope.SubmissionIdentifier,
                    RequestFingerprint = normalizedFingerprint
                }, cancellationToken);
            return inserted == 1;
        }

        public Task<FinancialSubmissionRecord> FindAsync(
            FinancialSubmissionScope scope, CancellationToken cancellationToken)
        {
            return _database.QuerySingleAsync<FinancialSubmissionRecord>(
                @"SELECT ""Id"", ""RequestFingerprint"", ""OutcomeStatusCode"",
                         ""OutcomeBody""
                  FROM ""FinancialSubmissions""
                  WHERE ""SocietyId"" = @SocietyId
                    AND ""ActorId"" = @ActorId
                    AND ""Operation"" = @Operation
                    AND DATALENGTH(""Operation"") = DATALENGTH(@Operation)
                    AND ""SubmissionIdentifier"" = @SubmissionIdentifier
                    AND DATALENGTH(""SubmissionIdentifier"") = DATALENGTH(@SubmissionIdentifier)",
                new
                {
                    scope.SocietyId,
                    ActorId = Guid.Parse(scope.ActorId),
                    scope.Operation,
                    scope.SubmissionIdentifier
                }, cancellationToken);
        }

        public void Remove(Guid submissionId)
        {
            _pendingId = submissionId;
            _removePending = true;
        }

        public void SetOutcome(Guid submissionId, FinancialOutcome outcome)
        {
            _pendingId = submissionId;
            _pendingOutcome = outcome ?? throw new ArgumentNullException(nameof(outcome));
        }

        public async Task SaveAsync(CancellationToken cancellationToken)
        {
            if (_removePending)
            {
                await _database.ExecuteAsync(
                    @"DELETE FROM ""FinancialSubmissions"" WHERE ""Id"" = @Id",
                    new { Id = _pendingId }, cancellationToken);
                _removePending = false;
            }
            if (_pendingOutcome != null)
            {
                await _database.ExecuteAsync(
                    @"UPDATE ""FinancialSubmissions""
                      SET ""OutcomeStatusCode"" = @StatusCode,
                          ""OutcomeBody"" = @JsonBody
                      WHERE ""Id"" = @Id",
                    new
                    {
                        Id = _pendingId,
                        _pendingOutcome.StatusCode,
                        _pendingOutcome.JsonBody
                    }, cancellationToken);
                _pendingOutcome = null;
            }
            await _database.FlushAuditAsync(cancellationToken);
        }

        private void Reset()
        {
            _removePending = false;
            _pendingId = Guid.Empty;
            _pendingOutcome = null;
        }
    }
}
