using System.Net.Http.Json;
using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace AppEng.Infrastructure.Language;

/// <summary>Google Cloud Translation — Basic (v2), xác thực bằng API key.</summary>
public class GoogleTranslationProvider(HttpClient http, IOptions<LanguageOptions> options) : ITranslationProvider
{
    private const string Service = "translation";
    private const int MaxSegmentsPerRequest = 100; // giới hạn của API là 128

    public Task<IReadOnlyList<string>> TranslateAsync(IReadOnlyList<string> texts, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken)
        => ExternalCall.RunAsync<IReadOnlyList<string>>(Service, async () =>
        {
            var settings = options.Value.Translation;
            if (string.IsNullOrWhiteSpace(settings.GoogleApiKey))
                throw new ExternalServiceException(Service, "Chưa cấu hình Language:Translation:GoogleApiKey.", notConfigured: true);

            var result = new List<string>(texts.Count);
            foreach (var chunk in texts.Chunk(MaxSegmentsPerRequest))
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, settings.GoogleBaseUrl)
                {
                    Content = JsonContent.Create(new { q = chunk, source = sourceLanguage, target = targetLanguage, format = "text" }),
                };
                request.Headers.Add("X-Goog-Api-Key", settings.GoogleApiKey);

                using var response = await http.SendAsync(request, cancellationToken);
                ExternalCall.EnsureSuccess(Service, response);

                var body = await response.Content.ReadFromJsonAsync<Response>(ExternalCall.Json, cancellationToken);
                var translations = body?.Data?.Translations;
                if (translations is null || translations.Count != chunk.Length)
                    throw new ExternalServiceException(Service, "Google Translation trả kết quả không khớp số câu gửi đi.");

                result.AddRange(translations.Select(t => t.TranslatedText ?? string.Empty));
            }
            return result;
        }, cancellationToken);

    internal record Response(ResponseData? Data);

    internal record ResponseData(List<Translation>? Translations);

    internal record Translation(string? TranslatedText);
}
