
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using PropertyOS.Api.Authorization;
using PropertyOS.Application.Abstractions;
using PropertyOS.Application.Authorization;

namespace PropertyOS.UnitTests.Authorization;

/// <summary>
/// Tests database-backed permission enforcement by the authorization filter.
/// </summary>
public sealed class PermissionAuthorizationFilterTests
{
    private static readonly Guid UserId =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid OrganizationId =
        Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>
    /// Verifies that unauthenticated users receive an unauthorized response.
    /// </summary>
    [Fact]
    public async Task UnauthenticatedUser_Returns401()
    {
        var resolver = new FakePermissionResolver();
        var filter = CreateFilter(resolver, OrganizationId);
        var context = CreateContext(
            authenticated: false,
            requiredPermissions: ["property.read"]);

        await filter.OnAuthorizationAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.HttpContext.Response.StatusCode);
        Assert.Equal(0, resolver.CallCount);
        Assert.IsType<EmptyResult>(context.Result);
    }

    /// <summary>
    /// Verifies that requests without permission requirements skip permission resolution.
    /// </summary>
    [Fact]
    public async Task NoRequiredPermission_AllowsRequestWithoutResolvingPermissions()
    {
        var resolver = new FakePermissionResolver();
        var filter = CreateFilter(resolver, OrganizationId);
        var context = CreateContext(authenticated: true);

        await filter.OnAuthorizationAsync(context);

        Assert.Null(context.Result);
        Assert.Equal(0, resolver.CallCount);
    }

    /// <summary>
    /// Verifies that anonymous endpoints bypass permission resolution.
    /// </summary>
    [Fact]
    public async Task AllowAnonymous_BypassesPermissionResolution()
    {
        var resolver = new FakePermissionResolver();
        var filter = CreateFilter(resolver, OrganizationId);
        var context = CreateContext(
            authenticated: false,
            requiredPermissions: ["property.read"],
            allowAnonymous: true);

        await filter.OnAuthorizationAsync(context);

        Assert.Null(context.Result);
        Assert.Equal(0, resolver.CallCount);
    }

    /// <summary>
    /// Verifies that users with the required database permission are authorized.
    /// </summary>
    [Fact]
    public async Task UserWithRequiredDatabasePermission_AllowsRequest()
    {
        var resolver = new FakePermissionResolver("property.read");
        var filter = CreateFilter(resolver, OrganizationId);
        var context = CreateContext(
            authenticated: true,
            requiredPermissions: ["property.read"]);

        await filter.OnAuthorizationAsync(context);

        Assert.Null(context.Result);
        Assert.Equal(1, resolver.CallCount);
        Assert.Equal(UserId, resolver.LastUserId);
        Assert.Equal(OrganizationId, resolver.LastOrganizationId);
    }

    /// <summary>
    /// Verifies that a permission claim cannot grant access without a database permission.
    /// </summary>
    [Fact]
    public async Task ForgedPermissionClaim_DoesNotGrantAccess()
    {
        var resolver = new FakePermissionResolver();
        var filter = CreateFilter(resolver, OrganizationId);
        var context = CreateContext(
            authenticated: true,
            requiredPermissions: ["property.read"],
            includePermissionClaim: true);

        await filter.OnAuthorizationAsync(context);

        Assert.Equal(StatusCodes.Status403Forbidden, context.HttpContext.Response.StatusCode);
        Assert.Equal(1, resolver.CallCount);
        Assert.IsType<EmptyResult>(context.Result);
    }

    /// <summary>
    /// Verifies that a missing organization context prevents permission resolution.
    /// </summary>
    [Fact]
    public async Task MissingOrganizationContext_Returns403WithoutResolvingPermissions()
    {
        var resolver = new FakePermissionResolver();
        var filter = CreateFilter(resolver, organizationId: null);
        var context = CreateContext(
            authenticated: true,
            requiredPermissions: ["property.read"]);

        await filter.OnAuthorizationAsync(context);

        Assert.Equal(StatusCodes.Status403Forbidden, context.HttpContext.Response.StatusCode);
        Assert.Equal(0, resolver.CallCount);
        Assert.IsType<EmptyResult>(context.Result);
    }

    /// <summary>
    /// Verifies that an organization context that is not resolved is rejected.
    /// </summary>
    [Fact]
    public async Task UnresolvedOrganizationContext_Returns403WithoutResolvingPermissions()
    {
        var resolver = new FakePermissionResolver();
        var organizationContext = new FakeOrganizationContext(
            OrganizationId,
            isResolved: false);
        var filter = CreateFilter(resolver, organizationContext);
        var context = CreateContext(
            authenticated: true,
            requiredPermissions: ["property.read"]);

        await filter.OnAuthorizationAsync(context);

        Assert.Equal(StatusCodes.Status403Forbidden, context.HttpContext.Response.StatusCode);
        Assert.Equal(0, resolver.CallCount);
        Assert.IsType<EmptyResult>(context.Result);
    }

    /// <summary>
    /// Verifies that an empty organization identifier is rejected.
    /// </summary>
    [Fact]
    public async Task EmptyOrganizationId_Returns403WithoutResolvingPermissions()
    {
        var resolver = new FakePermissionResolver();
        var organizationContext = new FakeOrganizationContext(
            Guid.Empty,
            isResolved: true);
        var filter = CreateFilter(resolver, organizationContext);
        var context = CreateContext(
            authenticated: true,
            requiredPermissions: ["property.read"]);

        await filter.OnAuthorizationAsync(context);

        Assert.Equal(StatusCodes.Status403Forbidden, context.HttpContext.Response.StatusCode);
        Assert.Equal(0, resolver.CallCount);
        Assert.IsType<EmptyResult>(context.Result);
    }

    /// <summary>
    /// Verifies that an invalid authenticated subject receives an unauthorized response.
    /// </summary>
    [Fact]
    public async Task InvalidSubjectClaim_Returns401()
    {
        var resolver = new FakePermissionResolver();
        var filter = CreateFilter(resolver, OrganizationId);
        var context = CreateContext(
            authenticated: true,
            requiredPermissions: ["property.read"],
            subject: "not-a-guid");

        await filter.OnAuthorizationAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.HttpContext.Response.StatusCode);
        Assert.Equal(0, resolver.CallCount);
        Assert.IsType<EmptyResult>(context.Result);
    }

    /// <summary>
    /// Verifies that all declared permissions are required for authorization.
    /// </summary>
    [Fact]
    public async Task MultipleRequiredPermissions_RequiresAllPermissions()
    {
        var resolver = new FakePermissionResolver("property.read");
        var filter = CreateFilter(resolver, OrganizationId);
        var context = CreateContext(
            authenticated: true,
            requiredPermissions: ["property.read", "property.update"]);

        await filter.OnAuthorizationAsync(context);

        Assert.Equal(StatusCodes.Status403Forbidden, context.HttpContext.Response.StatusCode);
        Assert.Equal(1, resolver.CallCount);
        Assert.IsType<EmptyResult>(context.Result);
    }

    /// <summary>
    /// Verifies that error details contain only the permissions the user is missing.
    /// </summary>
    [Fact]
    public async Task MissingPermissions_ReturnsOnlyMissingPermissionDetails()
    {
        var resolver = new FakePermissionResolver("property.read");
        var filter = CreateFilter(resolver, OrganizationId);
        var context = CreateContext(
            authenticated: true,
            requiredPermissions: ["property.read", "property.update"]);

        await filter.OnAuthorizationAsync(context);

        context.HttpContext.Response.Body.Position = 0;

        using var document = await JsonDocument.ParseAsync(
            context.HttpContext.Response.Body);

        var details = document.RootElement
            .GetProperty("error")
            .GetProperty("details");

        Assert.Equal(1, details.GetArrayLength());
        Assert.Equal(
            "property.update",
            details[0].GetProperty("field").GetString());
    }

    /// <summary>
    /// Verifies that permission comparisons are case-insensitive.
    /// </summary>
    [Fact]
    public async Task PermissionComparison_IsCaseInsensitive()
    {
        var resolver = new FakePermissionResolver("PROPERTY.READ");
        var filter = CreateFilter(resolver, OrganizationId);
        var context = CreateContext(
            authenticated: true,
            requiredPermissions: ["property.read"]);

        await filter.OnAuthorizationAsync(context);

        Assert.Null(context.Result);
        Assert.Equal(1, resolver.CallCount);
    }

    private static PermissionAuthorizationFilter CreateFilter(
        FakePermissionResolver resolver,
        Guid? organizationId)
    {
        return CreateFilter(
            resolver,
            new FakeOrganizationContext(organizationId));
    }

    private static PermissionAuthorizationFilter CreateFilter(
        FakePermissionResolver resolver,
        FakeOrganizationContext organizationContext)
    {
        return new PermissionAuthorizationFilter(
            resolver,
            organizationContext);
    }

    private static AuthorizationFilterContext CreateContext(
        bool authenticated,
        string[]? requiredPermissions = null,
        bool includePermissionClaim = false,
        string? subject = null,
        bool allowAnonymous = false)
    {
        var claims = new List<Claim>();

        if (authenticated)
        {
            claims.Add(new Claim("sub", subject ?? UserId.ToString()));
        }

        if (includePermissionClaim)
        {
            claims.Add(new Claim("permission", "property.read"));
        }

        var identity = new ClaimsIdentity(
            claims,
            authenticated ? "TestAuthentication" : null);

        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext
        {
            User = principal
        };

        httpContext.Response.Body = new MemoryStream();

        var metadata = (requiredPermissions ?? [])
            .Select(permission => new RequirePermissionAttribute(permission))
            .Cast<object>()
            .ToList();

        if (allowAnonymous)
        {
            metadata.Add(new AllowAnonymousAttribute());
        }

        var actionContext = new ActionContext(
            httpContext,
            new RouteData(),
            new ActionDescriptor
            {
                EndpointMetadata = metadata
            });

        return new AuthorizationFilterContext(
            actionContext,
            new List<IFilterMetadata>());
    }

    private sealed class FakePermissionResolver : IPermissionResolver
    {
        private readonly IReadOnlySet<string> _permissions;

        public FakePermissionResolver(params string[] permissions)
        {
            _permissions = new HashSet<string>(
                permissions,
                StringComparer.OrdinalIgnoreCase);
        }

        public int CallCount { get; private set; }
        public Guid? LastUserId { get; private set; }
        public Guid? LastOrganizationId { get; private set; }

        public Task<IReadOnlySet<string>> ResolveAsync(
            Guid supabaseAuthId,
            Guid organizationId,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastUserId = supabaseAuthId;
            LastOrganizationId = organizationId;

            return Task.FromResult(_permissions);
        }
    }

    private sealed class FakeOrganizationContext : IOrganizationContext
    {
        public FakeOrganizationContext(
            Guid? organizationId,
            bool? isResolved = null)
        {
            OrganizationId = organizationId;
            IsResolved = isResolved ?? organizationId.HasValue;
        }

        public Guid? OrganizationId { get; private set; }
        public bool IsResolved { get; private set; }

        public void SetOrganizationId(Guid organizationId)
        {
            OrganizationId = organizationId;
            IsResolved = true;
        }
    }
}