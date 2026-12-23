using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Security;
using SmartSociety.Infrastructure.Finance;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Documents;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Notifications;
using SmartSociety.Domain.Payments;

namespace SmartSociety.Infrastructure.Persistence;

public sealed class SocietyDbContext(DbContextOptions<SocietyDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<RefreshSession> RefreshSessions => Set<RefreshSession>();
    public DbSet<Society> Societies => Set<Society>();
    public DbSet<SocietyMembership> SocietyMemberships => Set<SocietyMembership>();
    public DbSet<SocietyRoleAssignment> SocietyRoleAssignments => Set<SocietyRoleAssignment>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<Wing> Wings => Set<Wing>();
    public DbSet<Floor> Floors => Set<Floor>();
    public DbSet<Flat> Flats => Set<Flat>();
    public DbSet<Resident> Residents => Set<Resident>();
    public DbSet<FamilyMember> FamilyMembers => Set<FamilyMember>();
    public DbSet<Ownership> Ownerships => Set<Ownership>();
    public DbSet<Occupancy> Occupancies => Set<Occupancy>();
    public DbSet<DirectoryVisibility> DirectoryVisibilities => Set<DirectoryVisibility>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<FinancialSubmission> FinancialSubmissions => Set<FinancialSubmission>();
    public DbSet<ChargeRule> ChargeRules => Set<ChargeRule>();
    public DbSet<PenaltyPolicy> PenaltyPolicies => Set<PenaltyPolicy>();
    public DbSet<PenaltySettlement> PenaltySettlements => Set<PenaltySettlement>();
    public DbSet<BillingCycle> BillingCycles => Set<BillingCycle>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<InvoicePaymentRequest> InvoicePaymentRequests => Set<InvoicePaymentRequest>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationDeliveryFailure> NotificationDeliveryFailures =>
        Set<NotificationDeliveryFailure>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<AdvanceBalance> AdvanceBalances => Set<AdvanceBalance>();
    public DbSet<AdvanceMovement> AdvanceMovements => Set<AdvanceMovement>();
    public DbSet<FinancialAdjustment> FinancialAdjustments => Set<FinancialAdjustment>();
    public DbSet<FinancialAdjustmentAllocation> FinancialAdjustmentAllocations =>
        Set<FinancialAdjustmentAllocation>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<RefreshSession>(entity =>
        {
            entity.HasKey(session => session.Id);
            entity.Property(session => session.TokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(session => session.TokenHash).IsUnique();
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(session => session.UserId);
        });
        builder.Entity<Society>(entity =>
        {
            entity.HasKey(society => society.Id);
            entity.Property(society => society.Name).IsRequired();
            entity.Property(society => society.Address).IsRequired();
            entity.Property(society => society.FinancialYearDefinition).IsRequired();
            entity.Property(society => society.Status).IsRequired();
        });
        builder.Entity<SocietyMembership>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_SocietyMembership_Status",
                "\"Status\" IN ('Active', 'Suspended', 'Ended')"));
            entity.HasKey(membership => membership.Id);
            entity.Property(membership => membership.UserId).IsRequired();
            entity.Property(membership => membership.Status).HasConversion<string>().IsRequired();
            entity.HasIndex(membership => new { membership.SocietyId, membership.UserId }).IsUnique();
            entity.HasOne<Society>().WithMany().HasForeignKey(membership => membership.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(membership => membership.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SocietyRoleAssignment>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_SocietyRoleAssignment_EffectiveDates",
                    "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                table.HasCheckConstraint(
                    "CK_SocietyRoleAssignment_Role",
                    "\"Role\" IN ('SocietyAdministrator', 'Treasurer', 'CommitteeMember', " +
                    "'FlatOwner', 'Tenant', 'MaintenanceStaff')");
            });
            entity.HasKey(assignment => assignment.Id);
            entity.Property(assignment => assignment.Role).IsRequired();
            entity.HasIndex(assignment => new { assignment.MembershipId, assignment.Role, assignment.EffectiveFrom })
                .IsUnique();
            entity.HasOne<SocietyMembership>().WithMany().HasForeignKey(assignment => assignment.MembershipId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<RolePermission>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_RolePermission_Role",
                "\"Role\" IN ('SocietyAdministrator', 'Treasurer', 'CommitteeMember', " +
                "'FlatOwner', 'Tenant', 'MaintenanceStaff')"));
            entity.HasKey(permission => permission.Id);
            entity.Property(permission => permission.Role).IsRequired();
            entity.Property(permission => permission.Resource).IsRequired();
            entity.Property(permission => permission.Action).IsRequired();
            entity.HasIndex(permission => new
                { permission.SocietyId, permission.Role, permission.Resource, permission.Action }).IsUnique();
            entity.HasOne<Society>().WithMany().HasForeignKey(permission => permission.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Building>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.Name }).IsUnique();
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Wing>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(item => new { item.BuildingId, item.Name }).IsUnique();
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.HasOne<Building>().WithMany()
                .HasForeignKey(item => new { item.BuildingId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Floor>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(item => new { item.WingId, item.Name }).IsUnique();
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.HasOne<Wing>().WithMany()
                .HasForeignKey(item => new { item.WingId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Flat>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Flat_Area", "\"Area\" > 0");
                table.HasCheckConstraint("CK_Flat_ParkingCount", "\"ParkingCount\" >= 0");
                table.HasCheckConstraint(
                    "CK_Flat_SharedParkingAllocation",
                    "(\"UsesSharedParking\" = TRUE AND \"ParkingCount\" > 0) OR " +
                    "(\"UsesSharedParking\" = FALSE AND \"ParkingCount\" = 0)");
                table.HasCheckConstraint(
                    "CK_Flat_OccupancyStatus",
                    "\"OccupancyStatus\" IN ('Vacant', 'OwnerOccupied', 'TenantOccupied')");
            });
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.Identifier).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Type).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Area).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.ParkingCount).IsRequired();
            entity.Property(item => item.UsesSharedParking).IsRequired();
            entity.Property(item => item.OccupancyStatus).HasConversion<string>().IsRequired();
            entity.HasIndex(item => new { item.FloorId, item.Identifier }).IsUnique();
            entity.HasOne<Floor>().WithMany()
                .HasForeignKey(item => new { item.FloorId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Resident>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Resident_Status", "\"Status\" IN ('Active', 'Inactive')"));
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.FullName).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Email).HasMaxLength(256);
            entity.Property(item => item.Phone).HasMaxLength(30);
            entity.Property(item => item.EmergencyContact).HasMaxLength(300);
            entity.Property(item => item.Status).HasConversion<string>()
                .HasDefaultValue(ResidentStatus.Active).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.UserId });
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FamilyMember>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Relationship).HasMaxLength(100).IsRequired();
            entity.HasIndex(item => new { item.ResidentId, item.Name, item.Relationship });
            entity.HasOne<Resident>().WithMany()
                .HasForeignKey(item => new { item.ResidentId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Ownership>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Ownership_EffectiveDates",
                "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\""));
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.SocietyId, item.FlatId, item.ResidentId, item.EffectiveFrom })
                .IsUnique();
            entity.HasOne<Flat>().WithMany()
                .HasForeignKey(item => new { item.FlatId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Resident>().WithMany()
                .HasForeignKey(item => new { item.ResidentId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Occupancy>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Occupancy_MoveDates",
                "\"MoveOutDate\" IS NULL OR \"MoveOutDate\" >= \"MoveInDate\""));
            entity.HasKey(item => item.Id);
            entity.Property(item => item.OccupantType).HasMaxLength(100).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.FlatId, item.ResidentId, item.MoveInDate })
                .IsUnique();
            entity.HasOne<Flat>().WithMany()
                .HasForeignKey(item => new { item.FlatId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Resident>().WithMany()
                .HasForeignKey(item => new { item.ResidentId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<DirectoryVisibility>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Subject).HasMaxLength(100).IsRequired();
            entity.Property(item => item.PermittedField).HasMaxLength(100).IsRequired();
            entity.Property(item => item.AudienceRole).HasMaxLength(100).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.Subject, item.PermittedField, item.AudienceRole })
                .IsUnique();
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Document>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.OwnerType).HasMaxLength(50).IsRequired();
            entity.Property(item => item.FileName).HasMaxLength(255).IsRequired();
            entity.Property(item => item.MediaType).HasMaxLength(100).IsRequired();
            entity.Property(item => item.StorageName).HasMaxLength(255).IsRequired();
            entity.Property(item => item.UploadedBy).IsRequired();
            entity.HasIndex(item => item.StorageName).IsUnique();
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.UploadedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuditEvent>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_AuditEvent_Outcome",
                "\"Outcome\" IN ('Allowed', 'Denied', 'Succeeded', 'Failed')"));
            entity.HasKey(auditEvent => auditEvent.Id);
            entity.Property(auditEvent => auditEvent.Action).IsRequired();
            entity.Property(auditEvent => auditEvent.ResourceType).IsRequired();
            entity.Property(auditEvent => auditEvent.Outcome).HasConversion<string>().IsRequired();
            entity.HasIndex(auditEvent => new { auditEvent.SocietyId, auditEvent.OccurredAt });
        });
        builder.Entity<FinancialSubmission>(entity =>
        {
            entity.HasKey(submission => submission.Id);
            entity.Property(submission => submission.ActorId).IsRequired();
            entity.Property(submission => submission.Operation).IsRequired();
            entity.Property(submission => submission.SubmissionIdentifier).IsRequired();
            entity.Property(submission => submission.RequestFingerprint).HasMaxLength(64).IsRequired();
            entity.HasIndex(submission => new
            {
                submission.SocietyId, submission.ActorId, submission.Operation, submission.SubmissionIdentifier
            }).IsUnique();
            entity.HasOne<Society>().WithMany().HasForeignKey(submission => submission.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(submission => submission.ActorId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ChargeRule>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_ChargeRule_EffectiveDates",
                    "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                table.HasCheckConstraint("CK_ChargeRule_Rate", "\"Rate\" >= 0");
                table.HasCheckConstraint(
                    "CK_ChargeRule_TaxRate", "\"TaxRate\" >= 0 AND \"TaxRate\" <= 100");
                table.HasCheckConstraint("CK_ChargeRule_Version", "\"Version\" > 0");
            });
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.Name).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Category).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Basis).HasConversion<string>().IsRequired();
            entity.Property(item => item.InvoiceGroup).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Applicability).HasConversion<string>().IsRequired();
            entity.Property(item => item.QuantitySource).HasConversion<string>().IsRequired();
            entity.Property(item => item.Rate).HasPrecision(18, 4).IsRequired();
            entity.Property(item => item.TaxRate).HasPrecision(7, 4).IsRequired();
            entity.Property(item => item.CreatedBy).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.Category, item.FlatId, item.EffectiveFrom });
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Flat>().WithMany()
                .HasForeignKey(item => new { item.FlatId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PenaltyPolicy>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_PenaltyPolicy_Dates",
                    "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                table.HasCheckConstraint("CK_PenaltyPolicy_MonthlyAmount", "\"MonthlyAmount\" >= 0");
                table.HasCheckConstraint(
                    "CK_PenaltyPolicy_TaxRate", "\"TaxRate\" >= 0 AND \"TaxRate\" <= 100");
            });
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.MonthlyAmount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.TaxRate).HasPrecision(7, 4).IsRequired();
            entity.Property(item => item.CreatedBy).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.EffectiveFrom }).IsUnique();
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PenaltySettlement>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_PenaltySettlement_Amounts",
                "\"Amount\" >= 0 AND \"TaxAmount\" >= 0 AND \"Amount\" + \"TaxAmount\" > 0"));
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.TaxAmount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.Source).HasConversion<string>().IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.InvoiceId, item.ReversedAt });
            entity.HasIndex(item => new { item.SocietyId, item.PaymentId, item.InvoiceId });
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Invoice>().WithMany()
                .HasForeignKey(item => new { item.InvoiceId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(item => new { item.PaymentId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BillingCycle>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_BillingCycle_Dates",
                    "\"EndDate\" >= \"StartDate\" AND \"DueDate\" >= \"EndDate\"");
            });
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.Name).HasMaxLength(100).IsRequired();
            entity.Property(item => item.CreatedBy).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.StartDate, item.EndDate }).IsUnique();
            entity.HasIndex(item => new { item.SocietyId, item.Name }).IsUnique();
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Invoice>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Invoice_Amounts",
                "\"Subtotal\" >= 0 AND \"TaxTotal\" >= 0 AND \"Total\" >= 0"));
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.Status).HasConversion<string>().IsRequired();
            entity.Property(item => item.Currency).HasMaxLength(3).IsRequired();
            entity.Property(item => item.InvoiceGroup).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Subtotal).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.TaxTotal).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.Total).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.CreatedBy).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.FlatId, item.CycleId, item.InvoiceGroup }).IsUnique();
            entity.HasIndex(item => new { item.SocietyId, item.IssueDate });
            entity.HasOne<Flat>().WithMany()
                .HasForeignKey(item => new { item.FlatId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BillingCycle>().WithMany()
                .HasForeignKey(item => new { item.CycleId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InvoicePaymentRequest>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_InvoicePaymentRequest_Amount", "\"Amount\" > 0");
                table.HasCheckConstraint(
                    "CK_InvoicePaymentRequest_Currency", "\"Currency\" = 'INR'");
                table.HasCheckConstraint(
                    "CK_InvoicePaymentRequest_Superseded",
                    "\"IsCurrent\" = TRUE OR \"SupersededAt\" IS NOT NULL");
            });
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.Reference).HasMaxLength(35).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.Currency).HasMaxLength(3).IsRequired();
            entity.Property(item => item.RecipientVpa).HasMaxLength(255).IsRequired();
            entity.Property(item => item.CreatedAt).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.Reference }).IsUnique();
            entity.HasIndex(item => new { item.SocietyId, item.InvoiceId })
                .IsUnique()
                .HasFilter("\"IsCurrent\" = TRUE");
            entity.HasOne<Invoice>().WithMany()
                .HasForeignKey(item => new { item.InvoiceId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InvoiceLine>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_InvoiceLine_Amounts",
                "\"Amount\" >= 0 AND \"TaxAmount\" >= 0 AND \"Quantity\" >= 0"));
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId, item.InvoiceId });
            entity.Property(item => item.LineCategory).HasConversion<string>().HasDefaultValue(InvoiceLineCategory.Original)
                .IsRequired();
            entity.Property(item => item.Category).HasMaxLength(100).IsRequired();
            entity.Property(item => item.RuleName).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Basis).HasConversion<string>().IsRequired();
            entity.Property(item => item.Quantity).HasPrecision(18, 4).IsRequired();
            entity.Property(item => item.UnitRate).HasPrecision(18, 4).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.TaxRate).HasPrecision(7, 4).IsRequired();
            entity.Property(item => item.TaxAmount).HasPrecision(18, 2).IsRequired();
            entity.HasIndex(item => new { item.InvoiceId, item.Category, item.RuleId }).IsUnique();
            entity.HasOne<Invoice>().WithMany()
                .HasForeignKey(item => new { item.InvoiceId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ChargeRule>().WithMany()
                .HasForeignKey(item => new { item.RuleId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Notification>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.RecipientUserId).IsRequired();
            entity.Property(item => item.EventType).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Title).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Message).HasMaxLength(1000).IsRequired();
            entity.Property(item => item.Channel).HasConversion<string>().IsRequired();
            entity.Property(item => item.DeliveryState).HasConversion<string>().IsRequired();
            entity.HasIndex(item => new
                { item.SocietyId, item.RecipientUserId, item.CreatedAt });
            entity.HasIndex(item => new
                { item.RecipientUserId, item.EventType, item.RelatedInvoiceId }).IsUnique();
            entity.HasIndex(item => new
                { item.RecipientUserId, item.EventType, item.RelatedPaymentId }).IsUnique();
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.RecipientUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Invoice>().WithMany()
                .HasForeignKey(item => new { item.RelatedInvoiceId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(item => new { item.RelatedPaymentId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<NotificationDeliveryFailure>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.RecipientUserId).IsRequired();
            entity.Property(item => item.EventType).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Reason).HasMaxLength(500).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.OccurredAt, item.Id });
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.RecipientUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Notification>().WithMany()
                .HasForeignKey(item => new { item.NotificationId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<Payment>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Payment_Amount", "\"Amount\" > 0");
                table.HasCheckConstraint("CK_Payment_Currency", "\"Currency\" = 'INR'");
                table.HasCheckConstraint(
                    "CK_Payment_Status", "\"Status\" IN ('Recorded', 'Reversed')");
            });
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId, item.FlatId });
            entity.Property(item => item.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.Currency).HasMaxLength(3).IsRequired();
            entity.Property(item => item.Mode).HasMaxLength(50).IsRequired();
            entity.Property(item => item.PayerReference).HasMaxLength(200).IsRequired();
            entity.Property(item => item.ExternalReference).HasMaxLength(200);
            entity.Property(item => item.Status).HasConversion<string>().IsRequired();
            entity.Property(item => item.CreatedBy).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.FlatId, item.PaymentDate, item.Id });
            entity.HasIndex(item => new { item.SocietyId, item.ExternalReference })
                .IsUnique()
                .HasFilter("\"ExternalReference\" IS NOT NULL");
            entity.HasOne<Society>().WithMany().HasForeignKey(item => item.SocietyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Flat>().WithMany()
                .HasForeignKey(item => new { item.FlatId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PaymentAllocation>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_PaymentAllocation_LineAmount", "\"LineAmount\" >= 0");
                table.HasCheckConstraint("CK_PaymentAllocation_TaxAmount", "\"TaxAmount\" >= 0");
                table.HasCheckConstraint(
                    "CK_PaymentAllocation_Amounts",
                    "\"Amount\" > 0 AND \"Amount\" = \"LineAmount\" + \"TaxAmount\"");
                table.HasCheckConstraint(
                    "CK_PaymentAllocation_Source", "\"Source\" IN ('Payment', 'Advance')");
            });
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId, item.PaymentId });
            entity.Property(item => item.LineAmount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.TaxAmount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.Source).HasConversion<string>().IsRequired();
            entity.HasIndex(item => new
                { item.SocietyId, item.InvoiceLineId, item.PaymentId });
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(item => new { item.PaymentId, item.SocietyId, item.FlatId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId, item.FlatId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Invoice>().WithMany()
                .HasForeignKey(item => new { item.InvoiceId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<InvoiceLine>().WithMany()
                .HasForeignKey(item => new
                    { item.InvoiceLineId, item.SocietyId, item.InvoiceId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId, item.InvoiceId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AdvanceBalance>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_AdvanceBalance_Amount", "\"Amount\" >= 0"));
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.SocietyId, item.FlatId });
            entity.Property(item => item.Amount).HasPrecision(18, 2).IsRequired();
            entity.HasOne<Flat>().WithMany()
                .HasForeignKey(item => new { item.FlatId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AdvanceMovement>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_AdvanceMovement_Amount", "\"Amount\" <> 0");
                table.HasCheckConstraint(
                    "CK_AdvanceMovement_RunningBalance", "\"RunningBalance\" >= 0");
                table.HasCheckConstraint(
                    "CK_AdvanceMovement_Kind",
                    "\"Kind\" IN ('Credit', 'Consumption', 'Reversal')");
            });
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.RunningBalance).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.Kind).HasConversion<string>().IsRequired();
            entity.Property(item => item.CreatedBy).IsRequired();
            entity.HasIndex(item => new
                { item.SocietyId, item.FlatId, item.SourcePaymentId, item.CreatedAt });
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(item => new { item.SourcePaymentId, item.SocietyId, item.FlatId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId, item.FlatId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PaymentAllocation>().WithMany()
                .HasForeignKey(item => new
                    { item.PaymentAllocationId, item.SocietyId, item.SourcePaymentId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId, item.PaymentId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FinancialAdjustment>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_FinancialAdjustment_Replacement",
                "\"ReplacementPaymentId\" IS NULL OR \"ReplacementPaymentId\" <> \"OriginalPaymentId\""));
            entity.HasKey(item => item.Id);
            entity.HasAlternateKey(item => new { item.Id, item.SocietyId });
            entity.Property(item => item.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(item => item.OriginalSnapshot).IsRequired();
            entity.Property(item => item.CorrectionSnapshot).IsRequired();
            entity.Property(item => item.CreatedBy).IsRequired();
            entity.HasIndex(item => new { item.SocietyId, item.OriginalPaymentId }).IsUnique();
            entity.HasIndex(item => new { item.SocietyId, item.ReplacementPaymentId })
                .IsUnique()
                .HasFilter("\"ReplacementPaymentId\" IS NOT NULL");
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(item => item.OriginalPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(item => item.ReplacementPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FinancialAdjustmentAllocation>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_FinancialAdjustmentAllocation_Amounts",
                    "\"Amount\" < 0 AND \"Amount\" = \"LineAmount\" + \"TaxAmount\" AND " +
                    "\"LineAmount\" <= 0 AND \"TaxAmount\" <= 0");
                table.HasCheckConstraint(
                    "CK_FinancialAdjustmentAllocation_Reversal",
                    "\"LineAmount\" < 0 OR \"TaxAmount\" < 0");
            });
            entity.HasKey(item => item.Id);
            entity.Property(item => item.LineAmount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.TaxAmount).HasPrecision(18, 2).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(18, 2).IsRequired();
            entity.HasIndex(item => new
                { item.SocietyId, item.FinancialAdjustmentId, item.OriginalAllocationId }).IsUnique();
            entity.HasOne<FinancialAdjustment>().WithMany()
                .HasForeignKey(item => new { item.FinancialAdjustmentId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PaymentAllocation>().WithMany()
                .HasForeignKey(item => item.OriginalAllocationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Invoice>().WithMany()
                .HasForeignKey(item => new { item.InvoiceId, item.SocietyId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<InvoiceLine>().WithMany()
                .HasForeignKey(item => new
                    { item.InvoiceLineId, item.SocietyId, item.InvoiceId })
                .HasPrincipalKey(item => new { item.Id, item.SocietyId, item.InvoiceId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        ConfigureCivilDateConversions(builder);
    }

    private static void ConfigureCivilDateConversions(ModelBuilder builder)
    {
        var civilDateConverter = new ValueConverter<CivilDate, DateOnly>(
            value => new DateOnly(value.Year, value.Month, value.Day),
            value => new CivilDate(value.Year, value.Month, value.Day));
        var nullableCivilDateConverter = new ValueConverter<CivilDate?, DateOnly?>(
            value => value.HasValue
                ? new DateOnly(value.Value.Year, value.Value.Month, value.Value.Day)
                : null,
            value => value.HasValue
                ? new CivilDate(value.Value.Year, value.Value.Month, value.Value.Day)
                : null);

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(CivilDate))
                {
                    property.SetValueConverter(civilDateConverter);
                    property.SetColumnType("date");
                }
                else if (property.ClrType == typeof(CivilDate?))
                {
                    property.SetValueConverter(nullableCivilDateConverter);
                    property.SetColumnType("date");
                }
            }
        }
    }
}
