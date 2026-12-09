using AppEng.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace AppEng.Web.Infrastructure;

/// <summary>
/// Kiểm tra permission ở tầng endpoint: <c>.RequirePermission(Permissions.Vocabulary.Create)</c>.
/// Dùng cho endpoint không đi qua Mediator; với command/query thì gắn <c>[Authorize(Permission = ...)]</c>.
/// Administrator luôn được qua (xử lý trong <see cref="IPermissionService"/>).
/// </summary>
public static class PermissionEndpointExtensions
{
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder
        => builder.RequireAuthorization(policy => policy
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(permission)));
}

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

public sealed class PermissionAuthorizationHandler(IPermissionService permissionService) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var userId = context.User.FindFirst("sub")?.Value;

        if (userId is not null && await permissionService.HasPermissionAsync(userId, requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
