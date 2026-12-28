namespace PropertyOS.Contracts.Organizations;

/// <summary>
/// Represents the response returned after creating an organization.
/// </summary>
/// <param name="Id">The unique organization identifier.</param>
/// <param name="Name">The organization's display name.</param>
/// <param name="Slug">The unique URL-friendly organization identifier.</param>
/// <param name="LegalName">The optional legal name of the organization.</param>
/// <param name="BillingEmail">The email address used for billing.</param>
/// <param name="SubscriptionPlan">The organization's subscription plan.</param>
/// <param name="CreatedAt">The date and time the organization was created.</param>
public sealed record CreateOrganizationResponse(
    Guid Id,
    string Name,
    string Slug,
    string? LegalName,
    string BillingEmail,
    string SubscriptionPlan,
    DateTimeOffset CreatedAt);