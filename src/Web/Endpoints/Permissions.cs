using AppEng.Application.RoleManagement;
using AppEng.Application.RoleManagement.Queries.GetPermissions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AppEng.Web.Endpoints;

public class Permissions : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetPermissions);
    }

    [EndpointSummary("Permission catalogue")]
    [EndpointDescription("All permissions grouped by module. Requires permission Roles.View.")]
    public static async Task<Ok<IReadOnlyList<PermissionGroupDto>>> GetPermissions(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetPermissionsQuery()));
}
