using System.Net.Http.Json;
using AppEng.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace AppEng.Infrastructure.Language;

/// <summary>
/// LanguageTool (https://languagetool.org/http-api) — API công khai miễn phí (giới hạn ~20 request/phút)
/// hoặc server tự host không giới hạn.
/// </summary>
public class LanguageToolGrammarChecker(HttpClient http, IOptions<LanguageOptions> options) : IGrammarChecker
{
    private const string Service = "grammar";

    public Task<IReadOnlyList<GrammarIssue>> CheckAsync(string text, CancellationToken cancellationToken)
        => ExternalCall.RunAsync<IReadOnlyList<GrammarIssue>>(Service, async () =>
        {
            var settings = options.Value.Grammar;
            var form = new Dictionary<string, string> { ["text"] = text, ["language"] = settings.Language };
            if (!string.IsNullOrWhiteSpace(settings.Username) && !string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                form["username"] = settings.Username;
                form["apiKey"] = settings.ApiKey;
            }

            using var response = await http.PostAsync("check", new FormUrlEncodedContent(form), cancellationToken);
            ExternalCall.EnsureSuccess(Service, response);

            var body = await response.Content.ReadFromJsonAsync<Response>(ExternalCall.Json, cancellationToken);
            return Map(body);
        }, cancellationToken);

    internal static IReadOnlyList<GrammarIssue> Map(Response? body)
        => (body?.Matches ?? [])
            .Where(m => !string.IsNullOrWhiteSpace(m.Message))
            .Select(m => new GrammarIssue(
                m.Offset,
                m.Length,
                m.Message!,
                (m.Replacements ?? []).Select(r => r.Value).Where(v => !string.IsNullOrEmpty(v)).Take(5).ToList()!,
                m.Rule?.Id ?? string.Empty,
                Classify(m.Rule?.IssueType, m.Rule?.Category?.Id)))
            .ToList();

    internal static GrammarIssueKind Classify(string? issueType, string? categoryId)
    {
        if (issueType == "misspelling" || categoryId == "TYPOS") return GrammarIssueKind.Spelling;
        if (categoryId is "PUNCTUATION" or "CASING" or "TYPOGRAPHY" || issueType == "typographical" || issueType == "whitespace") return GrammarIssueKind.Punctuation;
        if (categoryId is "STYLE" or "REDUNDANCY" or "PLAIN_ENGLISH" or "COLLOQUIALISMS" || issueType is "style" or "locale-violation" or "register") return GrammarIssueKind.Style;
        return GrammarIssueKind.Grammar;
    }

    internal record Response(List<Match>? Matches);

    internal record Match(string? Message, int Offset, int Length, List<Replacement>? Replacements, Rule? Rule);

    internal record Replacement(string? Value);

    internal record Rule(string? Id, string? IssueType, Category? Category);

    internal record Category(string? Id);
}
