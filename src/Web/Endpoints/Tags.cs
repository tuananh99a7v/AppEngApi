using AppEng.Application.Tags;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AppEng.Web.Endpoints;

public record TagRequest(string Name, string? Color = null);

public class Tags : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetTags);
        groupBuilder.MapPost(CreateTag);
        groupBuilder.MapPut(UpdateTag, "{id:guid}");
        groupBuilder.MapDelete(DeleteTag, "{id:guid}");
    }

    [EndpointSummary("List tags")]
    [EndpointDescription("All tags of the current user with the number of words in each.")]
    public static async Task<Ok<IReadOnlyList<TagDto>>> GetTags(ISender sender)
        => TypedResults.Ok(await sender.Send(new GetTagsQuery()));

    [EndpointSummary("Create tag")]
    public static async Task<Created<Guid>> CreateTag(ISender sender, TagRequest request)
    {
        var id = await sender.Send(new CreateTagCommand(request.Name, request.Color));
        return TypedResults.Created($"/api/{nameof(Tags)}/{id}", id);
    }

    [EndpointSummary("Update tag")]
    public static async Task<NoContent> UpdateTag(ISender sender, Guid id, TagRequest request)
    {
        await sender.Send(new UpdateTagCommand(id, request.Name, request.Color));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete tag")]
    [EndpointDescription("Deletes the tag; words are kept.")]
    public static async Task<NoContent> DeleteTag(ISender sender, Guid id)
    {
        await sender.Send(new DeleteTagCommand(id));
        return TypedResults.NoContent();
    }
}
