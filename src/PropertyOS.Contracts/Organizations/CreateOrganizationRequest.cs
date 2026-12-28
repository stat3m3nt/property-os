using System.ComponentModel.DataAnnotations;

namespace PropertyOS.Contracts.Organizations;

/// <summary>
/// Represents the request to create a new organization.
/// </summary>
/// <param name="Name">The organization's display name.</param>
/// <param name="Slug">The unique URL-friendly organization identifier.</param>
/// <param name="LegalName">The optional legal name of the organization.</param>
/// <param name="BillingEmail">The email address used for billing.</param>
public sealed record CreateOrganizationRequest(
    [Required]
    [StringLength(255)]
    string Name,

    [Required]
    [StringLength(100)]
    [RegularExpression(
        @"^[a-z0-9]+(?:-[a-z0-9]+)*$",
        ErrorMessage = "Slug must contain lowercase letters, numbers, and single hyphens only.")]
    string Slug,

    [StringLength(255)]
    string? LegalName,

    [Required]
    [StringLength(255)]
    [EmailAddress]
    string BillingEmail);