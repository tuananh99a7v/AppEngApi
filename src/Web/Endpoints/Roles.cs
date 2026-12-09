using AppEng.Application.RoleManagement;
using AppEng.Application.RoleManagement.Commands.CreateRole;
using AppEng.Application.RoleManagement.Commands.DeleteRole;
using AppEng.Application.RoleManagement.Commands.UpdateRole;
using AppEng.Application.RoleManagement.Queries.GetRole;
using AppEng.Application.RoleManagement.Queries.GetRoles;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AppEng.Web.Endpoints;

public record RoleRequest(string Name, IReadOnlyCollection<string> Permissions);

public class Roles : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetRoles);
        groupBuilder.MapGet(GetRole, "{id}");
        groupBuilder.MapPost(CreateRole);
        groupBuilder.MapPut(UpdateRole, "{id}");
        groupBuilder.MapDelete(DeleteRole, "{id}");
    }

    [EndpointSummary("List roles")]
    public static async Task<Ok<IReadOnlyList<RoleDto>>> GetRoles(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetRolesQuery()));

    [EndpointSummary("Get role")]
    public static async Task<Ok<RoleDto>> GetRole(ISender sender, string id)
        => TypedResults.Ok(await sender.Send(new GetRoleQuery(id)));

    [EndpointSummary("Create role")]
    public static async Task<Created<string>> CreateRole(ISender sender, RoleRequest request)
    {
        var id = await sender.Send(new CreateRoleCommand(request.Name, request.Permissions));
        return TypedResults.Created($"/api/{nameof(Roles)}/{id}", id);
    }

    [EndpointSummary("Update role")]
    [EndpointDescription("Renames the role and replaces its permissions.")]
    public static async Task<NoContent> UpdateRole(ISender sender, string id, RoleRequest request)
    {
        await sender.Send(new UpdateRoleCommand(id, request.Name, request.Permissions));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete role")]
    public static async Task<NoContent> DeleteRole(ISender sender, string id)
    {
        await sender.Send(new DeleteRoleCommand(id));
        return TypedResults.NoContent();
    }
}
