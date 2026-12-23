using Microsoft.EntityFrameworkCore;
using PropertyOS.Application.Abstractions;
using PropertyOS.Domain.Entities;
using PropertyOS.Domain.Enums;
using PropertyOS.Infrastructure.Data;

namespace PropertyOS.Infrastructure.Authorization;

/// <summary>
/// Resolves effective user permissions from database-backed role assignments.
/// </summary>
public sealed class PermissionResolver : IPermissionResolver
{
    private readonly PropertyOsDbContext _dbContext;

    /// <summary>
    /// Initializes the permission resolver.
    /// </summary>
    /// <param name="dbContext">The request-scoped database context.</param>
    public PermissionResolver(PropertyOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<string>> ResolveAsync(
        Guid supabaseAuthId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (supabaseAuthId == Guid.Empty || organizationId == Guid.Empty)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var permissionCodes = await _dbContext.Set<User>()
            .AsNoTracking()
            .Where(user =>
                user.SupabaseAuthId == supabaseAuthId
                && user.Status == UserStatus.Active
                && !user.IsDeleted)
            .SelectMany(user => user.UserOrganizationRoles)
            .Where(membership =>
                membership.OrganizationId == organizationId)
            .Where(membership =>
                (membership.Role.IsSystemRole
                    && membership.Role.OrganizationId == null)
                ||
                (!membership.Role.IsSystemRole
                    && membership.Role.OrganizationId == organizationId))
            .SelectMany(membership => membership.Role.RolePermissions)
            .Select(rolePermission => rolePermission.Permission.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        return new HashSet<string>(
            permissionCodes,
            StringComparer.OrdinalIgnoreCase);
    }
}