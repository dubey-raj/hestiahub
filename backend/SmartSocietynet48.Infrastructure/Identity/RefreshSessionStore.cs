using System;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Identity;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Identity
{
    public sealed class RefreshSessionStore : ISessionStore
    {
        private readonly DatabaseScope _database;

        public RefreshSessionStore(DatabaseScope database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public async Task<RefreshSessionRecord> CreateAsync(
            RefreshSessionCreation request, CancellationToken cancellationToken)
        {
            var id = Guid.NewGuid();
            var affected = await _database.ExecuteAsync(
                @"INSERT INTO ""RefreshSessions""
                  (""Id"", ""UserId"", ""TokenHash"", ""ExpiresAt"", ""RevokedAt"")
                  VALUES (@Id, @UserId, @TokenHash, @ExpiresAt, NULL)",
                new
                {
                    Id = id,
                    UserId = Guid.Parse(request.UserId),
                    request.TokenHash,
                    request.ExpiresAt
                }, cancellationToken);
            if (affected != 1)
                throw new InvalidOperationException("The refresh session was not created.");
            return new RefreshSessionRecord(
                id, request.UserId, request.TokenHash, request.ExpiresAt, null);
        }

        public async Task<RefreshSessionRecord> RotateAsync(
            RefreshSessionRotation request, CancellationToken cancellationToken)
        {
            return await _database.QuerySingleOrDefaultAsync<RefreshSessionRecord>(
                @"UPDATE ""RefreshSessions""
                  SET ""TokenHash"" = @ReplacementTokenHash,
                      ""ExpiresAt"" = @ReplacementExpiresAt
                  OUTPUT INSERTED.""Id"", LOWER(CONVERT(nvarchar(36), INSERTED.""UserId"")) AS ""UserId"",
                         INSERTED.""TokenHash"", INSERTED.""ExpiresAt"", INSERTED.""RevokedAt""
                  WHERE ""Id"" = @SessionId
                    AND ""TokenHash"" = @CurrentTokenHash
                    AND DATALENGTH(""TokenHash"") = DATALENGTH(@CurrentTokenHash)
                    AND ""RevokedAt"" IS NULL
                    AND ""ExpiresAt"" > @Now",
                new
                {
                    request.SessionId,
                    request.CurrentTokenHash,
                    request.ReplacementTokenHash,
                    request.ReplacementExpiresAt,
                    Now = DateTimeOffset.UtcNow
                }, cancellationToken);
        }

        public async Task<bool> RevokeAsync(
            string userId, string tokenHash, DateTimeOffset revokedAt,
            CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return false;
            var updated = await _database.ExecuteAsync(
                @"UPDATE ""RefreshSessions""
                  SET ""RevokedAt"" = @RevokedAt
                  WHERE ""UserId"" = @UserId AND ""TokenHash"" = @TokenHash
                    AND DATALENGTH(""TokenHash"") = DATALENGTH(@TokenHash)
                    AND ""RevokedAt"" IS NULL",
                new { UserId = id, TokenHash = tokenHash, RevokedAt = revokedAt },
                cancellationToken);
            return updated == 1;
        }

        public async Task<bool> IsActiveAsync(
            Guid sessionId, string userId, DateTimeOffset asOf,
            CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return false;
            var count = await _database.ExecuteScalarAsync<long>(
                @"SELECT COUNT(*) FROM ""RefreshSessions""
                  WHERE ""Id"" = @SessionId AND ""UserId"" = @UserId
                    AND ""RevokedAt"" IS NULL AND ""ExpiresAt"" > @AsOf",
                new { SessionId = sessionId, UserId = id, AsOf = asOf },
                cancellationToken);
            return count == 1;
        }

        public Task RevokeAllAsync(
            string userId, DateTimeOffset revokedAt,
            CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return Task.CompletedTask;
            return _database.ExecuteAsync(
                @"UPDATE ""RefreshSessions""
                  SET ""RevokedAt"" = @RevokedAt
                  WHERE ""UserId"" = @UserId AND ""RevokedAt"" IS NULL",
                new { UserId = id, RevokedAt = revokedAt },
                cancellationToken);
        }

        public Task<RefreshSessionRecord> FindByTokenHashAsync(
            string tokenHash, DateTimeOffset asOf, CancellationToken cancellationToken)
        {
            return _database.QuerySingleOrDefaultAsync<RefreshSessionRecord>(
                @"SELECT ""Id"", LOWER(CONVERT(nvarchar(36), ""UserId"")) AS ""UserId"", ""TokenHash"", ""ExpiresAt"", ""RevokedAt""
                  FROM ""RefreshSessions""
                  WHERE ""TokenHash"" = @TokenHash AND ""RevokedAt"" IS NULL
                    AND DATALENGTH(""TokenHash"") = DATALENGTH(@TokenHash)
                    AND ""ExpiresAt"" > @AsOf",
                new { TokenHash = tokenHash, AsOf = asOf }, cancellationToken);
        }
    }
}
