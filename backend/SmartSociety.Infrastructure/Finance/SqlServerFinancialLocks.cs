using Microsoft.EntityFrameworkCore;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Finance;

internal static class SqlServerFinancialLocks
{
    internal static async Task AcquireAsync(
        SocietyDbContext db, string resource, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("An active financial transaction is required.");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock
                @Resource = {resource},
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @DbPrincipal = N'public';
            IF @result < 0
                THROW 51000, 'Unable to acquire financial transaction lock.', 1;
            """, cancellationToken);
    }
}
