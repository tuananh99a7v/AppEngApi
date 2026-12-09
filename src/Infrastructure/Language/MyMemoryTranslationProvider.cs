using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace AppEng.Infrastructure.Language;

/// <summary>
/// https://mymemory.translated.net — miễn phí, không cần key (có hạn mức theo ngày).
/// Dùng cho môi trường dev / dự phòng khi chưa có key Google.
/// </summary>
public partial class MyMemoryTranslationProvider(HttpClient http, IOptions<LanguageOptions> options) : ITranslationProvider
{
    private const string Service = "translation";
    private const int MaxParallel = 4;

    public Task<IReadOnlyList<string>> TranslateAsync(IReadOnlyList<string> texts, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken)
        => ExternalCall.RunAsync<IReadOnlyList<string>>(Service, async () =>
        {
            // API chỉ nhận một câu mỗi request → gọi song song có giới hạn.
            using var gate = new SemaphoreSlim(MaxParallel);
            var tasks = texts.Select(async text =>
            {
                await gate.WaitAsync(cancellationToken);
                try { return await TranslateOneAsync(text, sourceLanguage, targetLanguage, cancellationToken); }
                finally { gate.Release(); }
            });
            return await Task.WhenAll(tasks);
        }, cancellationToken);

    private async Task<string> TranslateOneAsync(string text, string source, string target, CancellationToken cancellationToken)
    {
        var settings = options.Value.Translation;
        var url = $"{settings.MyMemoryBaseUrl}?q={Uri.EscapeDataString(text)}&langpair={source}|{target}";
        if (!string.IsNullOrWhiteSpace(settings.MyMemoryEmail)) url += $"&de={Uri.EscapeDataString(settings.MyMemoryEmail)}";

        using var response = await http.GetAsync(url, cancellationToken);
        ExternalCall.EnsureSuccess(Service, response);

        var body = await response.Content.ReadFromJsonAsync<Response>(ExternalCall.Json, cancellationToken);
        // responseStatus có lúc là số, có lúc là chuỗi.
        var status = body?.ResponseStatus.ValueKind switch
        {
            JsonValueKind.Number => body.ResponseStatus.GetInt32(),
            JsonValueKind.String when int.TryParse(body.ResponseStatus.GetString(), out var s) => s,
            _ => 0,
        };
        if (status != 200 || string.IsNullOrWhiteSpace(body?.ResponseData?.TranslatedText))
            // 403 = hết hạn mức ngày / cặp ngôn ngữ không hợp lệ; không đọc được mã ⇒ coi như 502.
            throw new ExternalServiceException(Service, ExternalCall.Describe(Service, status >= 400 ? (HttpStatusCode)status : HttpStatusCode.BadGateway));

        return Clean(body.ResponseData.TranslatedText);
    }

    /// <summary>Giải mã HTML entity và bỏ khoảng trắng thừa trước dấu câu ("chăm chỉ , siêng năng" → "chăm chỉ, siêng năng").</summary>
    internal static string Clean(string text)
        => SpaceBeforePunctuation().Replace(WebUtility.HtmlDecode(text), "$1").Trim();

    [GeneratedRegex(@"\s+([,.;:!?])")]
    private static partial Regex SpaceBeforePunctuation();

    internal record Response(ResponseData? ResponseData, JsonElement ResponseStatus);

    internal record ResponseData(string? TranslatedText);
}
