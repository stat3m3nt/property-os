using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PropertyOS.Api.Errors;
using PropertyOS.Application.Abstractions;
using PropertyOS.Application.Authorization;

namespace PropertyOS.Api.Authorization;

/// <summary>
/// Enforces permissions declared through <see cref="RequirePermissionAttribute"/>
/// using database-backed permission resolution.
/// </summary>
public sealed class PermissionAuthorizationFilter : IAsyncAuthorizationFilter
{
    private readonly IPermissionResolver _permissionResolver;
    private readonly IOrganizationContext _organizationContext;

    /// <summary>
    /// Initializes the permission authorization filter.
    /// </summary>
    /// <param name="permissionResolver">Resolves database-backed permissions.</param>
    /// <param name="organizationContext">Provides the validated organization context.</param>
    public PermissionAuthorizationFilter(
        IPermissionResolver permissionResolver,
        IOrganizationContext organizationContext)
    {
        _permissionResolver = permissionResolver;
        _organizationContext = organizationContext;
    }

    /// <inheritdoc />
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var endpointMetadata = context.ActionDescriptor.EndpointMetadata;

        if (endpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        var attributes = endpointMetadata
            .OfType<RequirePermissionAttribute>()
            .ToArray();

        if (attributes.Length == 0)
        {
            return;
        }

        var httpContext = context.HttpContext;
        var cancellationToken = httpContext.RequestAborted;

        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            await ApiErrorWriter.WriteAsync(
                httpContext,
                StatusCodes.Status401Unauthorized,
                ErrorCodes.Unauthorized,
                "Authentication is required.");

            context.Result = new EmptyResult();
            return;
        }

        var subject = httpContext.User.FindFirst("sub")?.Value
            ?? httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!Guid.TryParse(subject, out var supabaseAuthId))
        {
            await ApiErrorWriter.WriteAsync(
                httpContext,
                StatusCodes.Status401Unauthorized,
                ErrorCodes.Unauthorized,
                "The authenticated user identity is invalid.");

            context.Result = new EmptyResult();
            return;
        }

        if (!_organizationContext.IsResolved
            || !_organizationContext.OrganizationId.HasValue
            || _organizationContext.OrganizationId.Value == Guid.Empty)
        {
            await ApiErrorWriter.WriteAsync(
                httpContext,
                StatusCodes.Status403Forbidden,
                ErrorCodes.OrganizationAccessDenied,
                "A valid organization context is required.");

            context.Result = new EmptyResult();
            return;
        }

        var organizationId = _organizationContext.OrganizationId.Value;

        var permissions = await _permissionResolver.ResolveAsync(
            supabaseAuthId,
            organizationId,
            cancellationToken);

        var missingPermissions = attributes
            .Select(attribute => attribute.Permission)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(permission => !permissions.Contains(permission))
            .ToArray();

        if (missingPermissions.Length == 0)
        {
            return;
        }

        await ApiErrorWriter.WriteAsync(
            httpContext,
            StatusCodes.Status403Forbidden,
            ErrorCodes.InsufficientPermission,
            "You do not have the required permission to perform this action.",
            missingPermissions
                .Select(permission => new ErrorDetail(
                    permission,
                    "Required permission is not assigned to the user."))
                .ToArray());

        context.Result = new EmptyResult();
    }
}
