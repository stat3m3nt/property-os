namespace PropertyOS.Application.Abstractions;

/// <summary>
/// Resolves the effective permissions of an authenticated user
/// within a specific organization.
/// </summary>
public interface IPermissionResolver
{
    /// <summary>
    /// Gets the effective permissions for a Supabase-authenticated user
    /// within the specified organization.
    /// </summary>
    /// <param name="supabaseAuthId">The verified Supabase Auth user ID.</param>
    /// <param name="organizationId">The validated organization ID.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The effective permission codes.</returns>
    Task<IReadOnlySet<string>> ResolveAsync(
        Guid supabaseAuthId,
        Guid organizationId,
        CancellationToken cancellationToken = default);
}