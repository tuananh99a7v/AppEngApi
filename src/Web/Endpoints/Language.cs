using AppEng.Application.Language;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AppEng.Web.Endpoints;

public record TranslateRequest(string Text, string From = "en", string To = "vi");

public record GrammarRequest(string Text);

/// <summary>Tra từ, dịch, kiểm tra ngữ pháp — gọi dịch vụ ngoài qua backend (key không nằm trong app).</summary>
public class Language : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();
        groupBuilder.RequireRateLimiting(LanguageRateLimit.Policy);

        groupBuilder.MapGet(LookupWord, "lookup");
        groupBuilder.MapPost(Translate, "translate");
        groupBuilder.MapPost(CheckGrammar, "grammar");
    }

    [EndpointSummary("Look up a word")]
    [EndpointDescription("English dictionary data (IPA, audio, definitions, examples) plus a Vietnamese meaning suggestion. 503 if both dictionary and translation services are unavailable.")]
    public static async Task<Ok<WordLookupDto>> LookupWord(ISender sender, [FromQuery] string term)
        => TypedResults.Ok(await sender.Send(new LookupWordQuery(term)));

    [EndpointSummary("Translate text")]
    [EndpointDescription("Machine translation between 'en' and 'vi'. Results are cached.")]
    public static async Task<Ok<TranslationDto>> Translate(ISender sender, TranslateRequest request)
        => TypedResults.Ok(await sender.Send(new TranslateTextQuery(request.Text, request.From, request.To)));

    [EndpointSummary("Check grammar")]
    [EndpointDescription("Grammar, spelling and punctuation issues in English text (max 2000 characters).")]
    public static async Task<Ok<GrammarCheckDto>> CheckGrammar(ISender sender, GrammarRequest request)
        => TypedResults.Ok(await sender.Send(new CheckGrammarQuery(request.Text)));
}
