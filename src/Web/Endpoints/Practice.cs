using AppEng.Application.Practice;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AppEng.Web.Endpoints;

public record SentenceCheckRequest(Guid WordId, string Sentence);

public record TranslationCheckRequest(Guid WordId, int ExampleIndex, string Answer);

/// <summary>Bài tập tạo từ kho từ của người dùng.</summary>
public class Practice : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();
        groupBuilder.RequireRateLimiting(LanguageRateLimit.Policy);

        groupBuilder.MapGet(GetPracticeExercises, "exercises");
        groupBuilder.MapPost(CheckSentence, "sentence/check");
        groupBuilder.MapPost(CheckTranslation, "translation/check");
    }

    [EndpointSummary("Get exercises")]
    [EndpointDescription("type: cloze | sentence | translation. Words already being studied come first. May return fewer than 'count' (e.g. cloze needs examples that contain the word).")]
    public static async Task<Ok<IReadOnlyList<PracticeExerciseDto>>> GetPracticeExercises(ISender sender, [FromQuery] string type, [FromQuery] int? count)
        => TypedResults.Ok(await sender.Send(new GetPracticeExercisesQuery(
            QueryEnum.Parse<PracticeType>(type, nameof(type)) ?? throw new BadHttpRequestException("'type' is required."),
            count ?? 10)));

    [EndpointSummary("Check a sentence")]
    [EndpointDescription("Checks that the sentence uses the word (any inflected form) and reports grammar issues. Score 0–100.")]
    public static async Task<Ok<SentenceCheckDto>> CheckSentence(ISender sender, SentenceCheckRequest request)
        => TypedResults.Ok(await sender.Send(new CheckSentenceCommand(request.WordId, request.Sentence)));

    [EndpointSummary("Check a translation")]
    [EndpointDescription("Compares the answer with the original English example (word overlap, not meaning) and reports grammar issues. Score 0–100.")]
    public static async Task<Ok<TranslationCheckDto>> CheckTranslation(ISender sender, TranslationCheckRequest request)
        => TypedResults.Ok(await sender.Send(new CheckTranslationCommand(request.WordId, request.ExampleIndex, request.Answer)));
}
