using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PropertyOS.Domain.Entities;
using PropertyOS.Domain.Enums;

namespace PropertyOS.Infrastructure.Data.Configurations;

/// <summary>
/// Configures the database mapping for organization settings.
/// </summary>
public sealed class OrganizationSettingsConfiguration
    : IEntityTypeConfiguration<OrganizationSettings>
{
    /// <summary>
    /// Configures the organization settings table and relationships.
    /// </summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<OrganizationSettings> builder)
    {
        builder.ToTable("organization_settings", table =>
        {
            table.HasCheckConstraint(
                "CK_organization_settings_invoice_due_days",
                "\"InvoiceDueDays\" > 0");

            table.HasCheckConstraint(
                "CK_organization_settings_late_fee_grace_days",
                "\"LateFeeGraceDays\" >= 0");

            table.HasCheckConstraint(
                "CK_organization_settings_late_fee_flat_amount",
                "\"LateFeeFlatAmount\" >= 0");

            table.HasCheckConstraint(
                "CK_organization_settings_late_fee_percentage",
                "\"LateFeePercentage\" >= 0 AND \"LateFeePercentage\" <= 100");

            table.HasCheckConstraint(
                "CK_organization_settings_late_fee_calculation_type",
                "\"LateFeeCalculationType\" IN ('Flat', 'Percentage')");

            table.HasCheckConstraint(
                "CK_organization_settings_default_lease_term_months",
                "\"DefaultLeaseTermMonths\" > 0");
        });

        builder.HasKey(settings => settings.Id);

        builder.Property(settings => settings.Id)
            .ValueGeneratedOnAdd();

        builder.Property(settings => settings.OrganizationId)
            .IsRequired();

        // Localization

        builder.Property(settings => settings.DefaultCurrency)
            .HasMaxLength(3)
            .HasDefaultValue("CAD")
            .IsRequired();

        builder.Property(settings => settings.TimeZone)
            .HasMaxLength(100)
            .HasDefaultValue("America/Toronto")
            .IsRequired();

        builder.Property(settings => settings.DateFormat)
            .HasMaxLength(20)
            .HasDefaultValue("YYYY-MM-DD")
            .IsRequired();

        builder.Property(settings => settings.Language)
            .HasMaxLength(10)
            .HasDefaultValue("en")
            .IsRequired();

        // Billing

        builder.Property(settings => settings.InvoiceDueDays)
            .HasDefaultValue(30)
            .IsRequired();

        builder.Property(settings => settings.InvoiceNumberPrefix)
            .HasMaxLength(30)
            .HasDefaultValue("INV-")
            .IsRequired();

        builder.Property(settings => settings.AutoGenerateMonthlyRent)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(settings => settings.AllowPartialPayments)
            .HasDefaultValue(true)
            .IsRequired();

        // Late fees

        builder.Property(settings => settings.LateFeesEnabled)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(settings => settings.LateFeeGraceDays)
            .HasDefaultValue(5)
            .IsRequired();

        builder.Property(settings => settings.LateFeeCalculationType)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(LateFeeCalculationType.Flat)
            .IsRequired();

        builder.Property(settings => settings.LateFeeFlatAmount)
            .HasPrecision(18, 2)
            .HasDefaultValue(50.00m)
            .IsRequired();

        builder.Property(settings => settings.LateFeePercentage)
            .HasPrecision(5, 2)
            .HasDefaultValue(5.00m)
            .IsRequired();

        builder.Property(settings => settings.CompoundingLateFees)
            .HasDefaultValue(false)
            .IsRequired();

        // Maintenance

        builder.Property(settings => settings.MaintenanceAutoAssign)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(settings => settings.NotifyTenantsOnMaintenanceStatusChange)
            .HasDefaultValue(true)
            .IsRequired();

        // Leases

        builder.Property(settings => settings.DefaultLeaseTermMonths)
            .HasDefaultValue(12)
            .IsRequired();

        // Audit

        builder.Property(settings => settings.CreatedAt)
            .IsRequired();

        builder.Property(settings => settings.UpdatedAt)
            .IsRequired();

        // Organization relationship

        builder.HasOne(settings => settings.Organization)
            .WithOne(organization => organization.Settings)
            .HasForeignKey<OrganizationSettings>(
                settings => settings.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
