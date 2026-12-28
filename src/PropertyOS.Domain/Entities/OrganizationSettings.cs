using PropertyOS.Domain.Enums;

namespace PropertyOS.Domain.Entities;

/// <summary>
/// Represents the operational settings for an organization.
/// </summary>
public sealed class OrganizationSettings
{
    /// <summary>Gets or sets the settings identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the associated organization identifier.</summary>
    public Guid OrganizationId { get; set; }

    // Localization

    /// <summary>Gets or sets the organization's ISO currency code.</summary>
    public string DefaultCurrency { get; set; } = "CAD";

    /// <summary>Gets or sets the organization's IANA time zone.</summary>
    public string TimeZone { get; set; } = "America/Toronto";

    /// <summary>Gets or sets the preferred date display format.</summary>
    public string DateFormat { get; set; } = "YYYY-MM-DD";

    /// <summary>Gets or sets the preferred language code.</summary>
    public string Language { get; set; } = "en";

    // Billing

    /// <summary>Gets or sets the default number of days until an invoice is due.</summary>
    public int InvoiceDueDays { get; set; } = 30;

    /// <summary>Gets or sets the prefix used when generating invoice numbers.</summary>
    public string InvoiceNumberPrefix { get; set; } = "INV-";

    /// <summary>Gets or sets whether monthly rent invoices are generated automatically.</summary>
    public bool AutoGenerateMonthlyRent { get; set; }

    /// <summary>Gets or sets whether partial invoice payments are allowed.</summary>
    public bool AllowPartialPayments { get; set; } = true;

    // Late fees

    /// <summary>Gets or sets whether late fees are enabled for the organization.</summary>
    public bool LateFeesEnabled { get; set; }

    /// <summary>Gets or sets the number of grace days before late fees apply.</summary>
    public int LateFeeGraceDays { get; set; } = 5;

    /// <summary>Gets or sets the method used to calculate late fees.</summary>
    public LateFeeCalculationType LateFeeCalculationType { get; set; }
        = LateFeeCalculationType.Flat;

    /// <summary>Gets or sets the fixed late fee amount.</summary>
    public decimal LateFeeFlatAmount { get; set; } = 50.00m;

    /// <summary>Gets or sets the late fee percentage of the overdue balance.</summary>
    public decimal LateFeePercentage { get; set; } = 5.00m;

    /// <summary>Gets or sets whether late fees can compound.</summary>
    public bool CompoundingLateFees { get; set; }

    // Maintenance

    /// <summary>Gets or sets whether maintenance requests are automatically assigned.</summary>
    public bool MaintenanceAutoAssign { get; set; }

    /// <summary>Gets or sets whether tenants are notified when maintenance status changes.</summary>
    public bool NotifyTenantsOnMaintenanceStatusChange { get; set; } = true;

    // Leases

    /// <summary>Gets or sets the default lease duration in months.</summary>
    public int DefaultLeaseTermMonths { get; set; } = 12;

    // Audit

    /// <summary>Gets or sets the settings creation timestamp.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets the settings last updated timestamp.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Gets or sets the associated organization.</summary>
    public Organization Organization { get; set; } = null!;
}
