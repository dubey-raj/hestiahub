using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.SqlClient;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Auditing;

namespace SmartSocietynet48.Infrastructure.Persistence
{
    public sealed class DatabaseScope : IUnitOfWork, IDisposable
    {
        private readonly string _connectionString;
        private readonly List<AuditEvent> _auditEvents = new List<AuditEvent>();
        private bool _disposed;
        private SqlTransaction _transaction;

        public DatabaseScope(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("A database connection string is required.", nameof(connectionString));
            _connectionString = connectionString;
            Connection = new SqlConnection(connectionString);
        }

        public SqlConnection Connection { get; private set; }

        public IDbTransaction ActiveTransaction
        {
            get { return _transaction; }
        }

        public bool HasPendingWrites
        {
            get { return _auditEvents.Count != 0; }
        }

        public async Task OpenAsync(CancellationToken cancellationToken)
        {
            if (Connection.State == ConnectionState.Open)
                return;
            await Connection.OpenAsync(cancellationToken);
        }

        public Task BeginAsync(CancellationToken cancellationToken)
        {
            return BeginCoreAsync(cancellationToken);
        }

        private async Task BeginCoreAsync(CancellationToken cancellationToken)
        {
            await OpenAsync(cancellationToken);
            if (_transaction != null)
                throw new InvalidOperationException("A transaction is already active.");
            _transaction = Connection.BeginTransaction(IsolationLevel.Serializable);
        }

        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            if (_transaction == null)
                throw new InvalidOperationException("No transaction is active.");
            await FlushAuditAsync(cancellationToken);
            _transaction.Commit();
            _transaction.Dispose();
            _transaction = null;
        }

        public Task RollbackAsync(CancellationToken cancellationToken)
        {
            if (_transaction != null)
            {
                _transaction.Rollback();
                _transaction.Dispose();
                _transaction = null;
            }
            _auditEvents.Clear();
            return Task.CompletedTask;
        }

        public void Stage(AuditEvent auditEvent)
        {
            if (auditEvent == null)
                throw new ArgumentNullException(nameof(auditEvent));
            _auditEvents.Add(auditEvent);
        }

        public async Task FlushAuditAsync(CancellationToken cancellationToken)
        {
            await OpenAsync(cancellationToken);
            foreach (var item in _auditEvents)
            {
                await Connection.ExecuteAsync(new CommandDefinition(
                    @"INSERT INTO ""AuditEvents""
                      (""Id"", ""SocietyId"", ""ActorId"", ""Action"", ""ResourceType"", ""ResourceId"", ""OccurredAt"", ""Outcome"", ""TraceId"")
                      VALUES (@Id, @SocietyId, @ActorId, @Action, @ResourceType, @ResourceId, @OccurredAt, @Outcome, @TraceId)",
                    new
                    {
                        item.Id,
                        item.SocietyId,
                        item.ActorId,
                        item.Action,
                        item.ResourceType,
                        item.ResourceId,
                        item.OccurredAt,
                        Outcome = item.Outcome.ToString(),
                        item.TraceId
                    },
                    _transaction,
                    cancellationToken: cancellationToken));
            }
            _auditEvents.Clear();
        }

        public async Task<int> ExecuteAsync(string sql, object parameters, CancellationToken cancellationToken)
        {
            await OpenAsync(cancellationToken);
            return await Connection.ExecuteAsync(new CommandDefinition(
                sql, parameters, _transaction, cancellationToken: cancellationToken));
        }

        public async Task AcquireFinancialLockAsync(string resource, CancellationToken cancellationToken)
        {
            if (_transaction == null)
                throw new InvalidOperationException("An active financial transaction is required.");
            await ExecuteAsync(
                @"DECLARE @result int;
                  EXEC @result = sys.sp_getapplock
                      @Resource = @Resource, @LockMode = N'Exclusive',
                      @LockOwner = N'Transaction', @DbPrincipal = N'public';
                  IF @result < 0
                      THROW 51000, 'Unable to acquire financial transaction lock.', 1;",
                new { Resource = resource }, cancellationToken);
        }

        public async Task<T> ExecuteScalarAsync<T>(string sql, object parameters, CancellationToken cancellationToken)
        {
            await OpenAsync(cancellationToken);
            return await Connection.ExecuteScalarAsync<T>(new CommandDefinition(
                sql, parameters, _transaction, cancellationToken: cancellationToken));
        }

        public async Task<T> QuerySingleAsync<T>(string sql, object parameters, CancellationToken cancellationToken)
        {
            await OpenAsync(cancellationToken);
            return await Connection.QuerySingleAsync<T>(new CommandDefinition(
                sql, parameters, _transaction, cancellationToken: cancellationToken));
        }

        public async Task<T> QuerySingleOrDefaultAsync<T>(
            string sql, object parameters, CancellationToken cancellationToken)
        {
            await OpenAsync(cancellationToken);
            return await Connection.QuerySingleOrDefaultAsync<T>(new CommandDefinition(
                sql, parameters, _transaction, cancellationToken: cancellationToken));
        }

        public async Task<IReadOnlyList<T>> QueryAsync<T>(
            string sql, object parameters, CancellationToken cancellationToken)
        {
            await OpenAsync(cancellationToken);
            var rows = await Connection.QueryAsync<T>(new CommandDefinition(
                sql, parameters, _transaction, cancellationToken: cancellationToken));
            return new List<T>(rows);
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            if (_transaction != null)
                _transaction.Dispose();
            Connection.Dispose();
        }
    }

    public sealed class DatabaseAuditWriter : SmartSociety.Application.Auditing.IAuditWriter
    {
        private readonly DatabaseScope _database;

        public DatabaseAuditWriter(DatabaseScope database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public void Stage(AuditEvent auditEvent)
        {
            _database.Stage(auditEvent);
        }
    }

    public sealed class CompatibilityClock : IClock
    {
        public DateTimeOffset UtcNow
        {
            get { return DateTimeOffset.UtcNow; }
        }

        public CivilDate IndiaToday()
        {
            return CivilDate.FromDateTime(DateTimeOffset.UtcNow
                .ToOffset(TimeSpan.FromHours(5.5)).DateTime);
        }
    }
}
