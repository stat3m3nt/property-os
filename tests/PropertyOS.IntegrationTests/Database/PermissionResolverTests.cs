
using Microsoft.EntityFrameworkCore;
using PropertyOS.Domain.Enums;
using PropertyOS.Infrastructure.Authorization;
using PropertyOS.Infrastructure.Data;

namespace PropertyOS.IntegrationTests.Database;

/// <summary>
/// Verifies database-backed permission resolution against PostgreSQL using
/// the restricted application runtime role and tenant RLS policies.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class PermissionResolverTests
{
    private readonly PostgresFixture _fixture;

    /// <summary>
    /// Initializes a new instance of the permission resolver integration tests.
    /// </summary>
    /// <param name="fixture">The shared PostgreSQL integration-test fixture.</param>
    public PermissionResolverTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Verifies that permissions assigned to a global system role are resolved.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_ReturnsPermissionsFromGlobalSystemRole()
    {
        var organizationId = await _fixture.SeedOrganizationAsync();
        var (userId, authId) = await _fixture.SeedUserAsync();

        var roleId = await SeedRoleAsync(
            organizationId: null,
            isSystemRole: true);

        await SeedMembershipAsync(userId, organizationId, roleId);

        var permissionCode = await SeedPermissionAsync();
        await SeedRolePermissionAsync(roleId, permissionCode);

        var permissions = await ResolveAsync(authId, organizationId);

        Assert.Contains(permissionCode, permissions);
    }

    /// <summary>
    /// Verifies that permissions assigned to an organization-specific role are resolved.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_ReturnsPermissionsFromOrganizationRole()
    {
        var tenant = await _fixture.SeedTenantAsync();

        var permissionCode = await SeedPermissionAsync();
        await SeedRolePermissionAsync(tenant.RoleId, permissionCode);

        var permissions = await ResolveAsync(
            tenant.AuthId,
            tenant.OrganizationId);

        Assert.Contains(permissionCode, permissions);
    }

    /// <summary>
    /// Verifies that permissions belonging to another organization are not returned.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_DoesNotReturnPermissionsFromAnotherOrganization()
    {
        var organizationA = await _fixture.SeedOrganizationAsync();
        var organizationB = await _fixture.SeedOrganizationAsync();

        var (userId, authId) = await _fixture.SeedUserAsync();

        var roleA = await _fixture.SeedMembershipAsync(
            userId,
            organizationA);

        var roleB = await _fixture.SeedMembershipAsync(
            userId,
            organizationB);

        var permissionA = await SeedPermissionAsync();
        var permissionB = await SeedPermissionAsync();

        await SeedRolePermissionAsync(roleA, permissionA);
        await SeedRolePermissionAsync(roleB, permissionB);

        var permissionsA = await ResolveAsync(authId, organizationA);
        var permissionsB = await ResolveAsync(authId, organizationB);

        Assert.Contains(permissionA, permissionsA);
        Assert.DoesNotContain(permissionB, permissionsA);

        Assert.Contains(permissionB, permissionsB);
        Assert.DoesNotContain(permissionA, permissionsB);
    }

    /// <summary>
    /// Verifies that inactive users receive no resolved permissions.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_ReturnsNoPermissionsForInactiveUser()
    {
        var tenant = await _fixture.SeedTenantAsync();

        var permissionCode = await SeedPermissionAsync();
        await SeedRolePermissionAsync(tenant.RoleId, permissionCode);

        await _fixture.ExecuteAdminAsync(
            """
            UPDATE users
            SET "Status" = @status
            WHERE "Id" = @userId
            """,
            ("status", (int)UserStatus.Inactive),
            ("userId", tenant.UserId));

        var permissions = await ResolveAsync(
            tenant.AuthId,
            tenant.OrganizationId);

        Assert.Empty(permissions);
    }

    /// <summary>
    /// Verifies that soft-deleted users receive no resolved permissions.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_ReturnsNoPermissionsForDeletedUser()
    {
        var organizationId = await _fixture.SeedOrganizationAsync();

        var (userId, authId) = await _fixture.SeedUserAsync(
            isDeleted: true);

        var roleId = await _fixture.SeedMembershipAsync(
            userId,
            organizationId);

        var permissionCode = await SeedPermissionAsync();
        await SeedRolePermissionAsync(roleId, permissionCode);

        var permissions = await ResolveAsync(authId, organizationId);

        Assert.Empty(permissions);
    }

    /// <summary>
    /// Verifies that removing a role permission affects subsequent resolution.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_ReflectsPermissionRevocationOnNextResolution()
    {
        var tenant = await _fixture.SeedTenantAsync();

        var permissionCode = await SeedPermissionAsync();
        await SeedRolePermissionAsync(tenant.RoleId, permissionCode);

        var initialPermissions = await ResolveAsync(
            tenant.AuthId,
            tenant.OrganizationId);

        Assert.Contains(permissionCode, initialPermissions);

        await _fixture.ExecuteAdminAsync(
            """
            DELETE FROM role_permissions
            WHERE "RoleId" = @roleId
              AND "PermissionId" = (
                  SELECT "Id"
                  FROM permissions
                  WHERE "Code" = @code
              )
            """,
            ("roleId", tenant.RoleId),
            ("code", permissionCode));

        var updatedPermissions = await ResolveAsync(
            tenant.AuthId,
            tenant.OrganizationId);

        Assert.DoesNotContain(permissionCode, updatedPermissions);
    }

    /// <summary>
    /// Verifies that removing a user's role assignment affects subsequent resolution.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_ReflectsRoleRevocationOnNextResolution()
    {
        var tenant = await _fixture.SeedTenantAsync();

        var permissionCode = await SeedPermissionAsync();
        await SeedRolePermissionAsync(tenant.RoleId, permissionCode);

        var initialPermissions = await ResolveAsync(
            tenant.AuthId,
            tenant.OrganizationId);

        Assert.Contains(permissionCode, initialPermissions);

        await _fixture.ExecuteAdminAsync(
            """
            DELETE FROM user_organization_roles
            WHERE "UserId" = @userId
              AND "OrganizationId" = @organizationId
              AND "RoleId" = @roleId
            """,
            ("userId", tenant.UserId),
            ("organizationId", tenant.OrganizationId),
            ("roleId", tenant.RoleId));

        var updatedPermissions = await ResolveAsync(
            tenant.AuthId,
            tenant.OrganizationId);

        Assert.DoesNotContain(permissionCode, updatedPermissions);
    }

    /// <summary>
    /// Resolves permissions using the restricted runtime database role and
    /// a transaction-scoped organization context.
    /// </summary>
    /// <param name="authId">The user's Supabase authentication ID.</param>
    /// <param name="organizationId">The organization whose permissions are resolved.</param>
    /// <returns>The user's effective permissions within the organization.</returns>
    private async Task<IReadOnlySet<string>> ResolveAsync(
        Guid authId,
        Guid organizationId)
    {
        var options = new DbContextOptionsBuilder<PropertyOsDbContext>()
            .UseNpgsql(_fixture.RuntimeConnectionString)
            .Options;

        await using var db = new PropertyOsDbContext(options);

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT set_config('app.current_org_id', {organizationId.ToString()}, true)");

        var resolver = new PermissionResolver(db);

        var permissions = await resolver.ResolveAsync(
            authId,
            organizationId);

        await transaction.CommitAsync();

        return permissions;
    }

    /// <summary>
    /// Seeds a global or organization-specific role using the privileged test connection.
    /// </summary>
    /// <param name="organizationId">The owning organization, or null for a global role.</param>
    /// <param name="isSystemRole">Whether the role is a global system role.</param>
    /// <returns>The ID of the created role.</returns>
    private async Task<Guid> SeedRoleAsync(
        Guid? organizationId,
        bool isSystemRole)
    {
        var roleId = Guid.NewGuid();

        await _fixture.ExecuteAdminAsync(
            """
            INSERT INTO roles
                ("Id", "OrganizationId", "Name", "IsSystemRole",
                 "CreatedAt", "UpdatedAt")
            VALUES
                (@id, @organizationId, @name, @isSystemRole,
                 now(), now())
            """,
            ("id", roleId),
            ("organizationId", (object?)organizationId ?? DBNull.Value),
            ("name", "TestRole-" + roleId.ToString("N")),
            ("isSystemRole", isSystemRole));

        return roleId;
    }

    /// <summary>
    /// Assigns an existing role to a user within an organization.
    /// </summary>
    /// <param name="userId">The internal user ID.</param>
    /// <param name="organizationId">The organization ID.</param>
    /// <param name="roleId">The role ID to assign.</param>
    private async Task SeedMembershipAsync(
        Guid userId,
        Guid organizationId,
        Guid roleId)
    {
        await _fixture.ExecuteAdminAsync(
            """
            INSERT INTO user_organization_roles
                ("Id", "UserId", "RoleId", "OrganizationId", "AssignedAt")
            VALUES
                (gen_random_uuid(), @userId, @roleId, @organizationId, now())
            """,
            ("userId", userId),
            ("roleId", roleId),
            ("organizationId", organizationId));
    }

    /// <summary>
    /// Creates a permission in the global permission catalog.
    /// </summary>
    /// <returns>The unique code of the created permission.</returns>
    private async Task<string> SeedPermissionAsync()
    {
        var permissionId = Guid.NewGuid();
        var code = "test.permission." + Guid.NewGuid().ToString("N");

        await _fixture.ExecuteAdminAsync(
            """
            INSERT INTO permissions
                ("Id", "Code", "Description", "Domain",
                 "CreatedAt", "UpdatedAt")
            VALUES
                (@id, @code, @description, @domain, now(), now())
            """,
            ("id", permissionId),
            ("code", code),
            ("description", "Permission resolver integration test"),
            ("domain", "integration-test"));

        return code;
    }

    /// <summary>
    /// Assigns a permission to a role.
    /// </summary>
    /// <param name="roleId">The role receiving the permission.</param>
    /// <param name="permissionCode">The code of the permission being assigned.</param>
    private async Task SeedRolePermissionAsync(
        Guid roleId,
        string permissionCode)
    {
        await _fixture.ExecuteAdminAsync(
            """
            INSERT INTO role_permissions
                ("Id", "RoleId", "PermissionId", "CreatedAt")
            VALUES
                (
                    gen_random_uuid(),
                    @roleId,
                    (SELECT "Id" FROM permissions WHERE "Code" = @code),
                    now()
                )
            """,
            ("roleId", roleId),
            ("code", permissionCode));
    }
}
