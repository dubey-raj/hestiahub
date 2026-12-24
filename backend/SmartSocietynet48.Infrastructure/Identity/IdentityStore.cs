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
    public sealed class IdentityStore : IIdentityStore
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
                @"SELECT LOWER(CONVERT(nvarchar(36), ""Id"")) AS ""Id"", ""Email"", ""EmailConfirmed"", ""LockoutEnabled"", ""LockoutEnd"",
                  ""PasswordHash""
                  FROM ""AspNetUsers"" WHERE ""Id"" = @UserId",
                new { UserId = id }, cancellationToken);
            return await ToAccountAsync(row, cancellationToken);
        }

        public async Task<IdentityAccount> FindByNormalizedEmailAsync(
            string normalizedEmail, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<UserRow>(
                @"SELECT LOWER(CONVERT(nvarchar(36), ""Id"")) AS ""Id"", ""Email"", ""EmailConfirmed"", ""LockoutEnabled"", ""LockoutEnd"",
                  ""PasswordHash""
                  FROM ""AspNetUsers"" WHERE ""NormalizedEmail"" = @NormalizedEmail
                    AND DATALENGTH(""NormalizedEmail"") = DATALENGTH(@NormalizedEmail)",
                new { NormalizedEmail = Normalize(normalizedEmail) }, cancellationToken);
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
            string normalizedEmail, CancellationToken cancellationToken)
        {
            return await _database.QuerySingleOrDefaultAsync<UserPasswordRecord>(
                @"SELECT LOWER(CONVERT(nvarchar(36), ""Id"")) AS ""Id"", ""Email"", ""PasswordHash"", ""LockoutEnabled"", ""LockoutEnd""
                  FROM ""AspNetUsers"" WHERE ""NormalizedEmail"" = @Email
                    AND DATALENGTH(""NormalizedEmail"") = DATALENGTH(@Email)",
                new { Email = Normalize(normalizedEmail) }, cancellationToken);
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
            if (string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Password))
                throw new ArgumentException("Email and password are required.", nameof(request));
            string passwordError;
            if (!IdentityPasswordHasher.TryValidatePassword(
                    request.Password, out passwordError))
                throw new ArgumentException(passwordError, "Password");

            var email = request.Email.Trim();
            var normalized = Normalize(email);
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
                      VALUES (@Id, 0, @Stamp, @Email, 0, 1, NULL, @Normalized, @Normalized,
                              @PasswordHash, 0, @SecurityStamp, 0, @Email)",
                    new
                    {
                        Id = id,
                        Stamp = stamp,
                        Email = email,
                        Normalized = normalized,
                        PasswordHash = IdentityPasswordHasher.Hash(request.Password),
                        SecurityStamp = securityStamp
                    },
                    cancellationToken);
                if (inserted != 1)
                    throw new InvalidOperationException("The identity account was not created.");
                await AssignRolesCoreAsync(id, request.Roles ?? new List<string>(), cancellationToken);
                await _database.CommitAsync(cancellationToken);
                return new IdentityAccount(id.ToString("D"), email, false, true, false, request.Roles);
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
                row.Id, row.Email, row.EmailConfirmed, row.LockoutEnabled, locked, roles);
        }

        public static string Normalize(string value)
        {
            return (value ?? string.Empty).ToUpperInvariant();
        }

        private sealed class UserRow
        {
            public string Id { get; set; }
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
            public string Email { get; set; }
            public string PasswordHash { get; set; }
            public bool LockoutEnabled { get; set; }
            public DateTimeOffset? LockoutEnd { get; set; }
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
