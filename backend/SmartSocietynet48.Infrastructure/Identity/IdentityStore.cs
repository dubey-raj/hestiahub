using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Cryptography.KeyDerivation;
using SmartSociety.Application.Identity;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Identity
{
    public sealed class IdentityStore : IIdentityStore, IAccountCredentialStore
    {
        private static readonly RandomNumberGenerator Random = RandomNumberGenerator.Create();
        private readonly DatabaseScope _database;

        public IdentityStore(DatabaseScope database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public async Task<IdentityAccount> FindByIdAsync(
            string userId, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return null;
            var row = await _database.QuerySingleOrDefaultAsync<UserRow>(
                @"SELECT LOWER(CONVERT(nvarchar(36), ""Id"")) AS ""Id"", ""UserName"", ""Email"", ""EmailConfirmed"", ""LockoutEnabled"", ""LockoutEnd"",
                  ""PasswordHash""
                  FROM ""AspNetUsers"" WHERE ""Id"" = @UserId",
                new { UserId = id }, cancellationToken);
            return await ToAccountAsync(row, cancellationToken);
        }

        public async Task<IdentityAccount> FindByNormalizedEmailAsync(
            string normalizedEmail, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<UserRow>(
                @"SELECT LOWER(CONVERT(nvarchar(36), ""Id"")) AS ""Id"", ""UserName"", ""Email"", ""EmailConfirmed"", ""LockoutEnabled"", ""LockoutEnd"",
                  ""PasswordHash""
                  FROM ""AspNetUsers"" WHERE ""NormalizedEmail"" = @NormalizedEmail
                    AND DATALENGTH(""NormalizedEmail"") = DATALENGTH(@NormalizedEmail)",
                new { NormalizedEmail = Normalize(normalizedEmail) }, cancellationToken);
            return await ToAccountAsync(row, cancellationToken);
        }

        public async Task<IdentityAccount> FindByNormalizedUsernameAsync(
            string normalizedUsername, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<UserRow>(
                @"SELECT LOWER(CONVERT(nvarchar(36), ""Id"")) AS ""Id"", ""UserName"", ""Email"",
                  ""EmailConfirmed"", ""LockoutEnabled"", ""LockoutEnd"", ""PasswordHash""
                  FROM ""AspNetUsers"" WHERE ""NormalizedUserName"" = @NormalizedUserName
                    AND DATALENGTH(""NormalizedUserName"") = DATALENGTH(@NormalizedUserName)",
                new { NormalizedUserName = Normalize(normalizedUsername) },
                cancellationToken);
            return await ToAccountAsync(row, cancellationToken);
        }

        public async Task<IReadOnlyList<string>> GetRolesAsync(
            string userId, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return Array.Empty<string>();
            return await _database.QueryAsync<string>(
                @"SELECT r.""Name""
                  FROM ""AspNetRoles"" r
                  JOIN ""AspNetUserRoles"" ur ON ur.""RoleId"" = r.""Id""
                  WHERE ur.""UserId"" = @UserId
                  ORDER BY r.""Name""",
                new { UserId = id }, cancellationToken);
        }

        public async Task<bool> IsLockedOutAsync(
            string userId, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return false;
            var row = await _database.QuerySingleOrDefaultAsync<LockoutRow>(
                @"SELECT ""LockoutEnabled"", ""LockoutEnd""
                  FROM ""AspNetUsers"" WHERE ""Id"" = @UserId",
                new { UserId = id }, cancellationToken);
            return row != null && row.LockoutEnabled &&
                row.LockoutEnd.HasValue && row.LockoutEnd.Value > DateTimeOffset.UtcNow;
        }

        public Task<bool> VerifyPasswordAsync(
            string userId, string passwordHash, string password,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (passwordHash == null || password == null)
                return Task.FromResult(false);
            return Task.FromResult(IdentityPasswordHasher.Verify(passwordHash, password));
        }

        public async Task<UserPasswordRecord> GetPasswordRecordAsync(
            string normalizedUsername, CancellationToken cancellationToken)
        {
            return await _database.QuerySingleOrDefaultAsync<UserPasswordRecord>(
                @"SELECT LOWER(CONVERT(nvarchar(36), ""Id"")) AS ""Id"", ""UserName"", ""Email"",
                  ""PasswordHash"", ""LockoutEnabled"", ""LockoutEnd""
                  FROM ""AspNetUsers"" WHERE ""NormalizedUserName"" = @Username
                    AND DATALENGTH(""NormalizedUserName"") = DATALENGTH(@Username)",
                new { Username = Normalize(normalizedUsername) }, cancellationToken);
        }

        public async Task RecordFailedPasswordAsync(
            string userId, DateTimeOffset now, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return;
            await _database.ExecuteAsync(
                @"UPDATE ""AspNetUsers""
                  SET ""AccessFailedCount"" = ""AccessFailedCount"" + 1,
                      ""LockoutEnd"" = CASE
                        WHEN ""LockoutEnabled"" = 1 AND ""AccessFailedCount"" + 1 >= 5
                          THEN @LockoutEnd
                        ELSE ""LockoutEnd""
                      END,
                      ""ConcurrencyStamp"" = @ConcurrencyStamp
                  WHERE ""Id"" = @UserId",
                new
                {
                    UserId = id,
                    LockoutEnd = now.AddMinutes(5),
                    ConcurrencyStamp = Guid.NewGuid().ToString("N")
                }, cancellationToken);
        }

        public Task ResetFailedPasswordCountAsync(
            string userId, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return Task.CompletedTask;
            return _database.ExecuteAsync(
                @"UPDATE ""AspNetUsers""
                  SET ""AccessFailedCount"" = 0, ""LockoutEnd"" = NULL,
                      ""ConcurrencyStamp"" = @ConcurrencyStamp
                  WHERE ""Id"" = @UserId AND ""AccessFailedCount"" <> 0",
                new
                {
                    UserId = id,
                    ConcurrencyStamp = Guid.NewGuid().ToString("N")
                }, cancellationToken);
        }

        public async Task<IdentityAccount> CreateAsync(
            IdentityUserCreation request, CancellationToken cancellationToken)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            if (string.IsNullOrWhiteSpace(request.Username) ||
                string.IsNullOrWhiteSpace(request.Password))
                throw new ArgumentException("Username and password are required.", nameof(request));
            string passwordError;
            if (!IdentityPasswordHasher.TryValidatePassword(
                    request.Password, out passwordError))
                throw new ArgumentException(passwordError, "Password");

            var username = request.Username.Trim();
            var normalizedUsername = Normalize(username);
            var email = string.IsNullOrWhiteSpace(request.Email)
                ? null
                : request.Email.Trim();
            var normalizedEmail = email == null ? null : Normalize(email);
            var id = Guid.NewGuid();
            var stamp = Guid.NewGuid().ToString("N");
            var securityStamp = Guid.NewGuid().ToString("D");
            await _database.BeginAsync(cancellationToken);
            try
            {
                var inserted = await _database.ExecuteAsync(
                    @"INSERT INTO ""AspNetUsers""
                      (""Id"", ""AccessFailedCount"", ""ConcurrencyStamp"", ""Email"", ""EmailConfirmed"",
                       ""LockoutEnabled"", ""LockoutEnd"", ""NormalizedEmail"", ""NormalizedUserName"",
                       ""PasswordHash"", ""PhoneNumberConfirmed"", ""SecurityStamp"", ""TwoFactorEnabled"", ""UserName"")
                      VALUES (@Id, 0, @Stamp, @Email, 0, 1, NULL, @NormalizedEmail, @NormalizedUsername,
                              @PasswordHash, 0, @SecurityStamp, 0, @Username)",
                    new
                    {
                        Id = id,
                        Stamp = stamp,
                        Email = email,
                        NormalizedEmail = normalizedEmail,
                        NormalizedUsername = normalizedUsername,
                        Username = username,
                        PasswordHash = IdentityPasswordHasher.Hash(request.Password),
                        SecurityStamp = securityStamp
                    },
                    cancellationToken);
                if (inserted != 1)
                    throw new InvalidOperationException("The identity account was not created.");
                await AssignRolesCoreAsync(id, request.Roles ?? new List<string>(), cancellationToken);
                await _database.CommitAsync(cancellationToken);
                return new IdentityAccount(
                    id.ToString("D"), username, email, false, true, false, request.Roles);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task AssignRolesAsync(
            string userId, IReadOnlyList<string> roles, CancellationToken cancellationToken)
        {
            var id = Guid.Parse(userId);
            await _database.BeginAsync(cancellationToken);
            try
            {
                await AssignRolesCoreAsync(id, roles, cancellationToken);
                await _database.CommitAsync(cancellationToken);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<bool> IsPlatformAdministratorAsync(
            string userId, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return false;
            var role = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*)
                  FROM ""AspNetRoles"" r
                  JOIN ""AspNetUserRoles"" ur ON ur.""RoleId"" = r.""Id""
                  WHERE ur.""UserId"" = @UserId AND r.""Name"" = N'PlatformAdministrator'
                    AND DATALENGTH(r.""Name"") = DATALENGTH(N'PlatformAdministrator')",
                new { UserId = id }, cancellationToken);
            return role != 0;
        }

        public async Task<AccountCredentialStateRecord> FindAsync(
            string userId, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(userId, out var id))
                return null;
            var row = await _database.QuerySingleOrDefaultAsync<CredentialStateRow>(
                @"SELECT ""UserId"", ""MustChangePassword"", ""InitialPasswordIssuedAt"",
                         ""PasswordChangedAt"", ""LastResetBy"", ""LastResetAt""
                  FROM ""AccountCredentialStates"" WHERE ""UserId"" = @UserId",
                new { UserId = id }, cancellationToken);
            return row == null ? null : new AccountCredentialStateRecord(
                row.UserId.ToString("D"),
                row.MustChangePassword,
                row.InitialPasswordIssuedAt,
                row.PasswordChangedAt,
                row.LastResetBy?.ToString("D"),
                row.LastResetAt);
        }

        public async Task CreateAsync(
            AccountCredentialStateRecord state, CancellationToken cancellationToken)
        {
            await _database.ExecuteAsync(
                @"INSERT INTO ""AccountCredentialStates""
                  (""UserId"", ""MustChangePassword"", ""InitialPasswordIssuedAt"",
                   ""PasswordChangedAt"", ""LastResetBy"", ""LastResetAt"")
                  VALUES (@UserId, @MustChangePassword, @InitialPasswordIssuedAt,
                          @PasswordChangedAt, @LastResetBy, @LastResetAt)",
                new
                {
                    UserId = Guid.Parse(state.UserId),
                    state.MustChangePassword,
                    state.InitialPasswordIssuedAt,
                    state.PasswordChangedAt,
                    LastResetBy = state.LastResetBy == null
                        ? (Guid?)null
                        : Guid.Parse(state.LastResetBy),
                    state.LastResetAt
                }, cancellationToken);
        }

        public async Task<bool> ChangePasswordAsync(
            string username, string currentPassword, string newPassword,
            DateTimeOffset changedAt, CancellationToken cancellationToken)
        {
            var record = await GetPasswordRecordAsync(username, cancellationToken);
            if (record == null ||
                !IdentityPasswordHasher.Verify(record.PasswordHash, currentPassword) ||
                !IdentityPasswordHasher.TryValidatePassword(newPassword, out _))
                return false;
            var id = Guid.Parse(record.Id);
            await _database.BeginAsync(cancellationToken);
            try
            {
                await _database.ExecuteAsync(
                    @"UPDATE ""AspNetUsers""
                      SET ""PasswordHash"" = @PasswordHash,
                          ""SecurityStamp"" = @SecurityStamp,
                          ""ConcurrencyStamp"" = @ConcurrencyStamp
                      WHERE ""Id"" = @UserId",
                    new
                    {
                        UserId = id,
                        PasswordHash = IdentityPasswordHasher.Hash(newPassword),
                        SecurityStamp = Guid.NewGuid().ToString("D"),
                        ConcurrencyStamp = Guid.NewGuid().ToString("N")
                    }, cancellationToken);
                await _database.ExecuteAsync(
                    @"UPDATE ""AccountCredentialStates""
                      SET ""MustChangePassword"" = 0, ""PasswordChangedAt"" = @ChangedAt
                      WHERE ""UserId"" = @UserId",
                    new { UserId = id, ChangedAt = changedAt }, cancellationToken);
                await _database.ExecuteAsync(
                    @"UPDATE ""RefreshSessions"" SET ""RevokedAt"" = @ChangedAt
                      WHERE ""UserId"" = @UserId AND ""RevokedAt"" IS NULL",
                    new { UserId = id, ChangedAt = changedAt }, cancellationToken);
                await _database.CommitAsync(cancellationToken);
                return true;
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<string> ResetPasswordAsync(
            string userId, string actorId, string temporaryPassword,
            DateTimeOffset resetAt, CancellationToken cancellationToken)
        {
            var id = Guid.Parse(userId);
            var actor = Guid.Parse(actorId);
            if (!IdentityPasswordHasher.TryValidatePassword(
                    temporaryPassword, out var passwordError))
                throw new ArgumentException(passwordError, "temporaryPassword");
            await _database.BeginAsync(cancellationToken);
            try
            {
                var updated = await _database.ExecuteAsync(
                    @"UPDATE ""AspNetUsers""
                      SET ""PasswordHash"" = @PasswordHash,
                          ""SecurityStamp"" = @SecurityStamp,
                          ""ConcurrencyStamp"" = @ConcurrencyStamp
                      WHERE ""Id"" = @UserId",
                    new
                    {
                        UserId = id,
                        PasswordHash = IdentityPasswordHasher.Hash(temporaryPassword),
                        SecurityStamp = Guid.NewGuid().ToString("D"),
                        ConcurrencyStamp = Guid.NewGuid().ToString("N")
                    }, cancellationToken);
                if (updated != 1)
                    throw new InvalidOperationException("The user account does not exist.");
                await _database.ExecuteAsync(
                    @"MERGE ""AccountCredentialStates"" WITH (HOLDLOCK) AS ""target""
                      USING (SELECT @UserId AS ""UserId"") AS ""source""
                      ON ""target"".""UserId"" = ""source"".""UserId""
                      WHEN MATCHED THEN UPDATE SET
                        ""MustChangePassword"" = 1, ""LastResetBy"" = @ActorId, ""LastResetAt"" = @ResetAt
                      WHEN NOT MATCHED THEN INSERT
                        (""UserId"", ""MustChangePassword"", ""InitialPasswordIssuedAt"",
                         ""PasswordChangedAt"", ""LastResetBy"", ""LastResetAt"")
                        VALUES (@UserId, 1, @ResetAt, NULL, @ActorId, @ResetAt);",
                    new { UserId = id, ActorId = actor, ResetAt = resetAt },
                    cancellationToken);
                await _database.ExecuteAsync(
                    @"UPDATE ""RefreshSessions"" SET ""RevokedAt"" = @ResetAt
                      WHERE ""UserId"" = @UserId AND ""RevokedAt"" IS NULL",
                    new { UserId = id, ResetAt = resetAt }, cancellationToken);
                await _database.CommitAsync(cancellationToken);
                return temporaryPassword;
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        private async Task AssignRolesCoreAsync(
            Guid userId, IReadOnlyList<string> roles, CancellationToken cancellationToken)
        {
            foreach (var role in roles.Distinct(StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(role))
                    continue;
                var roleId = await _database.ExecuteScalarAsync<Guid>(
                    @"DECLARE @RoleId uniqueidentifier;
                      SELECT @RoleId = ""Id"" FROM ""AspNetRoles"" WITH (UPDLOCK, HOLDLOCK)
                      WHERE ""NormalizedName"" = @Normalized
                        AND DATALENGTH(""NormalizedName"") = DATALENGTH(@Normalized);
                      IF @RoleId IS NULL
                      BEGIN
                          SET @RoleId = @Id;
                          INSERT INTO ""AspNetRoles"" (""Id"", ""ConcurrencyStamp"", ""Name"", ""NormalizedName"")
                          VALUES (@RoleId, @Stamp, @Name, @Normalized);
                      END
                      ELSE
                          UPDATE ""AspNetRoles"" SET ""Name"" = @Name WHERE ""Id"" = @RoleId;
                      SELECT @RoleId;",
                    new
                    {
                        Id = Guid.NewGuid(),
                        Stamp = Guid.NewGuid().ToString("N"),
                        Name = role,
                        Normalized = Normalize(role)
                    },
                    cancellationToken);
                await _database.ExecuteAsync(
                    @"IF NOT EXISTS (SELECT 1 FROM ""AspNetUserRoles"" WITH (UPDLOCK, HOLDLOCK)
                                     WHERE ""UserId"" = @UserId AND ""RoleId"" = @RoleId)
                          INSERT INTO ""AspNetUserRoles"" (""UserId"", ""RoleId"") VALUES (@UserId, @RoleId);",
                    new { UserId = userId, RoleId = roleId }, cancellationToken);
            }
        }

        private async Task<IdentityAccount> ToAccountAsync(
            UserRow row, CancellationToken cancellationToken)
        {
            if (row == null)
                return null;
            var roles = await GetRolesAsync(row.Id, cancellationToken);
            var locked = row.LockoutEnabled &&
                row.LockoutEnd.HasValue && row.LockoutEnd.Value > DateTimeOffset.UtcNow;
            return new IdentityAccount(
                row.Id, row.UserName, row.Email,
                row.EmailConfirmed, row.LockoutEnabled, locked, roles);
        }

        public static string Normalize(string value)
        {
            return (value ?? string.Empty).ToUpperInvariant();
        }

        private sealed class UserRow
        {
            public string Id { get; set; }
            public string UserName { get; set; }
            public string Email { get; set; }
            public bool EmailConfirmed { get; set; }
            public bool LockoutEnabled { get; set; }
            public DateTimeOffset? LockoutEnd { get; set; }
            public string PasswordHash { get; set; }
        }

        private sealed class LockoutRow
        {
            public bool LockoutEnabled { get; set; }
            public DateTimeOffset? LockoutEnd { get; set; }
        }

        public sealed class UserPasswordRecord
        {
            public string Id { get; set; }
            public string UserName { get; set; }
            public string Email { get; set; }
            public string PasswordHash { get; set; }
            public bool LockoutEnabled { get; set; }
            public DateTimeOffset? LockoutEnd { get; set; }
        }

        private sealed class CredentialStateRow
        {
            public Guid UserId { get; set; }
            public bool MustChangePassword { get; set; }
            public DateTimeOffset InitialPasswordIssuedAt { get; set; }
            public DateTimeOffset? PasswordChangedAt { get; set; }
            public Guid? LastResetBy { get; set; }
            public DateTimeOffset? LastResetAt { get; set; }
        }
    }

    public static class IdentityPasswordHasher
    {
        private const byte Version = 0x01;
        private const int Iterations = 100000;
        private const int SaltLength = 16;
        private const int SubkeyLength = 32;

        public static string Hash(string password)
        {
            var salt = new byte[SaltLength];
            using (var random = RandomNumberGenerator.Create())
                random.GetBytes(salt);
            var subkey = Derive(password, salt, Iterations, SubkeyLength, 2);
            var output = new byte[13 + SaltLength + SubkeyLength];
            output[0] = Version;
            WriteNetworkOrder(output, 1, 2);
            WriteNetworkOrder(output, 5, Iterations);
            WriteNetworkOrder(output, 9, SaltLength);
            Buffer.BlockCopy(salt, 0, output, 13, SaltLength);
            Buffer.BlockCopy(subkey, 0, output, 13 + SaltLength, SubkeyLength);
            return Convert.ToBase64String(output);
        }

        public static bool TryValidatePassword(string password, out string error)
        {
            if (password == null || password.Length < 6)
            {
                error = "Passwords must be at least 6 characters.";
                return false;
            }
            if (!password.Any(char.IsLower))
            {
                error = "Passwords must have at least one lowercase character.";
                return false;
            }
            if (!password.Any(char.IsUpper))
            {
                error = "Passwords must have at least one uppercase character.";
                return false;
            }
            if (!password.Any(char.IsDigit))
            {
                error = "Passwords must have at least one digit.";
                return false;
            }
            if (!password.Any(character =>
                !char.IsLetterOrDigit(character)))
            {
                error = "Passwords must have at least one non-alphanumeric character.";
                return false;
            }
            if (new HashSet<char>(password).Count < 1)
            {
                error = "Passwords must use at least one unique character.";
                return false;
            }
            error = null;
            return true;
        }

        public static bool Verify(string encoded, string password)
        {
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(encoded);
            }
            catch (FormatException)
            {
                return false;
            }
            if (bytes.Length < 17 || bytes[0] != Version)
                return false;
            var prf = ReadNetworkOrder(bytes, 1);
            var iterations = ReadNetworkOrder(bytes, 5);
            var saltLength = ReadNetworkOrder(bytes, 9);
            if (prf != 0 && prf != 1 && prf != 2)
                return false;
            if (iterations < 1 || saltLength < 1 ||
                saltLength > bytes.Length - 13 - 1)
                return false;
            var subkeyLength = bytes.Length - 13 - saltLength;
            if (subkeyLength < 16)
                return false;
            var salt = new byte[saltLength];
            var expected = new byte[subkeyLength];
            Buffer.BlockCopy(bytes, 13, salt, 0, saltLength);
            Buffer.BlockCopy(bytes, 13 + saltLength, expected, 0, subkeyLength);
            var actual = Derive(password, salt, iterations, subkeyLength, prf);
            return FixedTimeEquals(actual, expected);
        }

        private static byte[] Derive(
            string password, byte[] salt, int iterations, int length, int prf)
        {
            var algorithm = prf == 0 ? KeyDerivationPrf.HMACSHA1
                : prf == 2 ? KeyDerivationPrf.HMACSHA512
                : KeyDerivationPrf.HMACSHA256;
            return KeyDerivation.Pbkdf2(
                password, salt, algorithm, iterations, length);
        }

        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            uint difference = (uint)(left.Length ^ right.Length);
            for (var index = 0; index < left.Length && index < right.Length; index++)
                difference |= (uint)(left[index] ^ right[index]);
            return difference == 0;
        }

        private static int ReadNetworkOrder(byte[] buffer, int offset)
        {
            return ((int)buffer[offset] << 24) |
                   ((int)buffer[offset + 1] << 16) |
                   ((int)buffer[offset + 2] << 8) |
                   buffer[offset + 3];
        }

        private static void WriteNetworkOrder(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }
    }
}
