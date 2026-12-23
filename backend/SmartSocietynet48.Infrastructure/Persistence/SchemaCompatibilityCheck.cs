using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SmartSocietynet48.Infrastructure.Persistence
{
    public sealed class SchemaCompatibilityException : InvalidOperationException
    {
        public SchemaCompatibilityException(string message)
            : base(message)
        {
        }
    }

    public sealed class SchemaCompatibilityCheck
    {
        private const string RequiredMigration = "20261212094813_InvoicePaymentRequests";
        private static readonly string[] RequiredTables =
        {
            "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "RefreshSessions",
            "Societies", "SocietyMemberships", "SocietyRoleAssignments", "RolePermissions",
            "Buildings", "Wings", "Floors", "Flats", "Residents", "FamilyMembers",
            "Ownerships", "Occupancies", "DirectoryVisibilities", "Documents", "AuditEvents",
            "ChargeRules", "PenaltyPolicies", "BillingCycles", "Invoices", "InvoiceLines",
            "InvoicePaymentRequests", "Payments", "PaymentAllocations", "AdvanceBalances",
            "AdvanceMovements", "FinancialAdjustments", "FinancialAdjustmentAllocations",
            "Notifications", "NotificationDeliveryFailures", "FinancialSubmissions"
        };

        public async Task ValidateAsync(
            DatabaseScope database, CancellationToken cancellationToken)
        {
            if (database == null)
                throw new ArgumentNullException(nameof(database));

            var migration = await database.ExecuteScalarAsync<string>(
                @"SELECT ""MigrationId"" FROM ""__EFMigrationsHistory""
                  WHERE ""MigrationId"" = @Migration", new { Migration = RequiredMigration },
                cancellationToken);
            if (!string.Equals(migration, RequiredMigration, StringComparison.Ordinal))
                throw new SchemaCompatibilityException(
                    "The existing PostgreSQL schema is older than the compatible migration version.");

            var tableRows = await database.QueryAsync<TableRow>(
                @"SELECT table_name AS ""Name""
                  FROM information_schema.tables
                  WHERE table_schema = 'public' AND table_name = ANY(@Names)",
                new { Names = RequiredTables }, cancellationToken);
            var actual = new HashSet<string>(
                tableRows.Select(item => item.Name), StringComparer.Ordinal);
            var missing = RequiredTables.Where(item => !actual.Contains(item)).ToArray();
            if (missing.Length != 0)
                throw new SchemaCompatibilityException(
                    "The existing PostgreSQL schema is missing required tables.");
        }

        private sealed class TableRow
        {
            public string Name { get; set; }
        }
    }
}
