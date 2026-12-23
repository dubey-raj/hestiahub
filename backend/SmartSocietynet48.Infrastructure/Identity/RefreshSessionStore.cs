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
                    request.UserId,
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
                  WHERE ""Id"" = @SessionId
                    AND ""TokenHash"" = @CurrentTokenHash
                    AND ""RevokedAt"" IS NULL
                    AND ""ExpiresAt"" > @Now
                  RETURNING ""Id"", ""UserId"", ""TokenHash"", ""ExpiresAt"", ""RevokedAt""",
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
            var updated = await _database.ExecuteAsync(
                @"UPDATE ""RefreshSessions""
                  SET ""RevokedAt"" = @RevokedAt
                  WHERE ""UserId"" = @UserId AND ""TokenHash"" = @TokenHash
                    AND ""RevokedAt"" IS NULL",
                new { UserId = userId, TokenHash = tokenHash, RevokedAt = revokedAt },
                cancellationToken);
            return updated == 1;
        }

        public async Task<bool> IsActiveAsync(
            Guid sessionId, string userId, DateTimeOffset asOf,
            CancellationToken cancellationToken)
        {
            var count = await _database.ExecuteScalarAsync<long>(
                @"SELECT COUNT(*) FROM ""RefreshSessions""
                  WHERE ""Id"" = @SessionId AND ""UserId"" = @UserId
                    AND ""RevokedAt"" IS NULL AND ""ExpiresAt"" > @AsOf",
                new { SessionId = sessionId, UserId = userId, AsOf = asOf },
                cancellationToken);
            return count == 1;
        }

        public Task<RefreshSessionRecord> FindByTokenHashAsync(
            string tokenHash, DateTimeOffset asOf, CancellationToken cancellationToken)
        {
            return _database.QuerySingleOrDefaultAsync<RefreshSessionRecord>(
                @"SELECT ""Id"", ""UserId"", ""TokenHash"", ""ExpiresAt"", ""RevokedAt""
                  FROM ""RefreshSessions""
                  WHERE ""TokenHash"" = @TokenHash AND ""RevokedAt"" IS NULL
                    AND ""ExpiresAt"" > @AsOf",
                new { TokenHash = tokenHash, AsOf = asOf }, cancellationToken);
        }
    }
}
