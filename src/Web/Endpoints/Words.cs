using AppEng.Application.Common.Models;
using AppEng.Application.Study;
using AppEng.Application.Words;
using AppEng.Application.Words.Commands;
using AppEng.Application.Words.Queries;
using AppEng.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AppEng.Web.Endpoints;

public record WordRequest(
    string Term,
    string Meaning,
    PartOfSpeech PartOfSpeech = PartOfSpeech.Other,
    string? Ipa = null,
    IReadOnlyList<ExampleDto>? Examples = null,
    string? Note = null,
    string? AudioUrl = null,
    IReadOnlyList<string>? Tags = null,
    WordSource Source = WordSource.Manual);

public class Words : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetWords);
        groupBuilder.MapGet(GetWord, "{id:guid}");
        groupBuilder.MapPost(CreateWord);
        groupBuilder.MapPut(UpdateWord, "{id:guid}");
        groupBuilder.MapDelete(DeleteWord, "{id:guid}");
        groupBuilder.MapPost(ResetWordProgress, "{id:guid}/reset");
    }

    [EndpointSummary("List words")]
    [EndpointDescription("Search (accent-insensitive) and filter by tag, added date (study days) and learning status. Paged.")]
    public static async Task<Ok<PagedResult<WordListItemDto>>> GetWords(
        ISender sender,
        [FromQuery] string? search,
        [FromQuery] string? tag,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] string? status,
        [FromQuery] string? sort,
        [FromQuery] int? page,
        [FromQuery] int? pageSize)
        => TypedResults.Ok(await sender.Send(new GetWordsQuery(
            search, tag, from, to,
            QueryEnum.Parse<LearningStatus>(status, nameof(status)),
            QueryEnum.Parse<WordSort>(sort, nameof(sort)) ?? WordSort.Newest,
            page ?? 1,
            pageSize ?? 20)));

    [EndpointSummary("Get word")]
    public static async Task<Ok<WordDto>> GetWord(ISender sender, Guid id)
        => TypedResults.Ok(await sender.Send(new GetWordQuery(id)));

    [EndpointSummary("Add word")]
    [EndpointDescription("Creates the word with a new review card. 409 if the same term + part of speech already exists.")]
    public static async Task<Created<Guid>> CreateWord(ISender sender, WordRequest request)
    {
        var id = await sender.Send(new CreateWordCommand(
            request.Term, request.Meaning, request.PartOfSpeech, request.Ipa, request.Examples, request.Note, request.AudioUrl, request.Tags, request.Source));
        return TypedResults.Created($"/api/{nameof(Words)}/{id}", id);
    }

    [EndpointSummary("Update word")]
    public static async Task<NoContent> UpdateWord(ISender sender, Guid id, WordRequest request)
    {
        await sender.Send(new UpdateWordCommand(
            id, request.Term, request.Meaning, request.PartOfSpeech, request.Ipa, request.Examples, request.Note, request.AudioUrl, request.Tags));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete word")]
    [EndpointDescription("Deletes the word with its review card and review history.")]
    public static async Task<NoContent> DeleteWord(ISender sender, Guid id)
    {
        await sender.Send(new DeleteWordCommand(id));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Reset progress")]
    [EndpointDescription("Puts the word back to 'new' so it is learned from scratch. History is kept.")]
    public static async Task<NoContent> ResetWordProgress(ISender sender, Guid id)
    {
        await sender.Send(new ResetWordProgressCommand(id));
        return TypedResults.NoContent();
    }
}
