using System.Net;
using System.Text.Json;
using AppEng.Application.Common.Exceptions;

namespace AppEng.Infrastructure.Language;

/// <summary>Chuẩn hoá lỗi khi gọi dịch vụ ngoài thành <see cref="ExternalServiceException"/>.</summary>
internal static class ExternalCall
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<T> RunAsync<T>(string service, Func<Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call();
        }
        catch (ExternalServiceException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw new ExternalServiceException(service, Describe(service, ex.StatusCode), ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ExternalServiceException(service, $"Dịch vụ {service} không phản hồi.", ex);
        }
        // Timeout của resilience handler (Polly).
        catch (Polly.Timeout.TimeoutRejectedException ex)
        {
            throw new ExternalServiceException(service, $"Dịch vụ {service} không phản hồi.", ex);
        }
        // Circuit breaker đang mở / bị rate limiter của resilience handler từ chối.
        catch (Polly.ExecutionRejectedException ex)
        {
            throw new ExternalServiceException(service, $"Dịch vụ {service} tạm thời không khả dụng, thử lại sau.", ex);
        }
        catch (JsonException ex)
        {
            throw new ExternalServiceException(service, $"Dịch vụ {service} trả dữ liệu không đúng định dạng.", ex);
        }
    }

    public static string Describe(string service, HttpStatusCode? status) => status switch
    {
        HttpStatusCode.TooManyRequests => $"Dịch vụ {service} đang quá tải hoặc đã hết hạn mức, thử lại sau.",
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => $"Dịch vụ {service} từ chối truy cập (kiểm tra API key / hạn mức).",
        null => $"Không kết nối được dịch vụ {service}.",
        _ => $"Dịch vụ {service} lỗi ({(int)status}).",
    };

    public static void EnsureSuccess(string service, HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new ExternalServiceException(service, Describe(service, response.StatusCode));
    }
}

/// <summary>Dùng khi một dịch vụ bị tắt trong cấu hình (Provider = "None").</summary>
internal sealed class DisabledLanguageService(string service) :
    Application.Common.Interfaces.IDictionaryProvider,
    Application.Common.Interfaces.ITranslationProvider,
    Application.Common.Interfaces.IGrammarChecker
{
    private ExternalServiceException NotConfigured()
        => new(service, $"Dịch vụ {service} chưa được cấu hình trên server.", notConfigured: true);

    public Task<Application.Common.Interfaces.DictionaryEntry?> LookupAsync(string term, CancellationToken cancellationToken) => throw NotConfigured();

    public Task<IReadOnlyList<string>> TranslateAsync(IReadOnlyList<string> texts, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken) => throw NotConfigured();

    public Task<IReadOnlyList<Application.Common.Interfaces.GrammarIssue>> CheckAsync(string text, CancellationToken cancellationToken) => throw NotConfigured();
}
