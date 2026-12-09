using AppEng.Application.UserManagement;
using AppEng.Application.UserManagement.Commands.SetUserRoles;
using AppEng.Application.UserManagement.Queries.GetUsers;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AppEng.Web.Endpoints;

public record SetUserRolesRequest(IReadOnlyCollection<string> Roles);

public class Users : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetUsers);
        groupBuilder.MapPut(SetUserRoles, "{id}/roles");
    }

    [EndpointSummary("List users")]
    [EndpointDescription("Requires permission Users.View.")]
    public static async Task<Ok<IReadOnlyList<UserDto>>> GetUsers(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetUsersQuery()));

    [EndpointSummary("Set user roles")]
    [EndpointDescription("Replaces all roles of a user. Requires permission Users.ManageRoles. Only Administrators can grant or revoke the Administrator role.")]
    public static async Task<NoContent> SetUserRoles(ISender sender, string id, SetUserRolesRequest request)
    {
        await sender.Send(new SetUserRolesCommand(id, request.Roles));
        return TypedResults.NoContent();
    }
}
