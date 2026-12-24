using System.Data;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Api.Auth;

public static class InitialPlatformAdminProvisioner
{
    public static async Task RunAsync(IServiceProvider services)
    {
        Console.Write("Administrator email: ");
        var email = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new InvalidOperationException("An administrator email is required.");
        }

        var password = ReadPassword("Administrator password: ");
        var confirmation = ReadPassword("Confirm password: ");
        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Passwords do not match.");
        }

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SocietyDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock
                @Resource = N'HestiaHub.InitialPlatformAdmin',
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @DbPrincipal = N'public';
            IF @result < 0
                THROW 51000, 'Unable to acquire initial administrator provisioning lock.', 1;
            """);

        if (await users.Users.AnyAsync() || await roles.RoleExistsAsync(SocietyRoleNames.PlatformAdministrator))
        {
            throw new InvalidOperationException(
                "Initial provisioning requires an empty user database and no existing platform administrator role.");
        }

        EnsureSucceeded(await roles.CreateAsync(new IdentityRole(SocietyRoleNames.PlatformAdministrator)));
        var user = new IdentityUser { UserName = email, Email = email, LockoutEnabled = true };
        EnsureSucceeded(await users.CreateAsync(user, password));
        EnsureSucceeded(await users.AddToRoleAsync(user, SocietyRoleNames.PlatformAdministrator));
        await transaction.CommitAsync();

        Console.WriteLine("Initial platform administrator identity created. Authorization is not yet implemented.");
    }

    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? throw new InvalidOperationException("Password input is required.");
        }

        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return value.ToString();
            }

            if (key.Key == ConsoleKey.Backspace && value.Length > 0)
            {
                value.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                value.Append(key.KeyChar);
            }
        }
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Identity provisioning failed: " + string.Join("; ", result.Errors.Select(error => error.Description)));
        }
    }
}
