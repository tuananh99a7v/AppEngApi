using AppEng.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AppEng.Infrastructure.Language;

/// <summary>
/// Đăng ký từ điển / dịch / ngữ pháp theo cấu hình. Thêm nhà cung cấp mới: viết class implement interface
/// tương ứng ở Application và thêm một nhánh ở đây — handler, API và app không phải đổi.
/// </summary>
public static class LanguageServiceRegistration
{
    private const string UserAgent = "AppEng/1.0";

    public static void AddLanguageServices(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        var section = builder.Configuration.GetSection(LanguageOptions.SectionName);
        services.Configure<LanguageOptions>(section);
        var settings = section.Get<LanguageOptions>() ?? new LanguageOptions();

        services.AddScoped<LookupCacheStore>();

        // Từ điển
        services.AddHttpClient<FreeDictionaryProvider>(c =>
        {
            c.BaseAddress = new Uri(EnsureSlash(settings.Dictionary.BaseUrl));
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        services.AddScoped<IDictionaryProvider>(sp => Is(settings.Dictionary.Provider, TranslationProviders.FreeDictionary)
            ? new CachedDictionaryProvider(sp.GetRequiredService<FreeDictionaryProvider>(), sp.GetRequiredService<LookupCacheStore>(), TranslationProviders.FreeDictionary)
            : new DisabledLanguageService("dictionary"));

        // Dịch
        services.AddHttpClient<GoogleTranslationProvider>(c => c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent));
        services.AddHttpClient<MyMemoryTranslationProvider>(c => c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent));
        services.AddScoped<ITranslationProvider>(sp =>
        {
            var provider = settings.Translation.Provider;
            ITranslationProvider? inner =
                Is(provider, TranslationProviders.Google) ? sp.GetRequiredService<GoogleTranslationProvider>()
                : Is(provider, TranslationProviders.MyMemory) ? sp.GetRequiredService<MyMemoryTranslationProvider>()
                : null;
            return inner is null
                ? new DisabledLanguageService("translation")
                : new CachedTranslationProvider(inner, sp.GetRequiredService<LookupCacheStore>(), provider);
        });

        // Ngữ pháp (không cache: nội dung người dùng viết hầu như không lặp lại)
        services.AddHttpClient<LanguageToolGrammarChecker>(c =>
        {
            c.BaseAddress = new Uri(EnsureSlash(settings.Grammar.BaseUrl));
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        services.AddScoped<IGrammarChecker>(sp => Is(settings.Grammar.Provider, TranslationProviders.LanguageTool)
            ? sp.GetRequiredService<LanguageToolGrammarChecker>()
            : new DisabledLanguageService("grammar"));

        services.AddHostedService<LanguageStartupReport>();
    }

    private static bool Is(string? value, string provider) => string.Equals(value, provider, StringComparison.OrdinalIgnoreCase);

    private static string EnsureSlash(string url) => url.EndsWith('/') ? url : url + "/";

    /// <summary>Ghi log nhà cung cấp đang dùng lúc khởi động; cảnh báo nếu Google thiếu API key.</summary>
    private sealed class LanguageStartupReport(IOptions<LanguageOptions> options, ILogger<LanguageStartupReport> logger) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            var o = options.Value;
            logger.LogInformation("Language services: dictionary={Dictionary}, translation={Translation}, grammar={Grammar}",
                o.Dictionary.Provider, o.Translation.Provider, o.Grammar.Provider);
            if (Is(o.Translation.Provider, TranslationProviders.Google) && string.IsNullOrWhiteSpace(o.Translation.GoogleApiKey))
                logger.LogWarning("Language:Translation:Provider = Google nhưng chưa có Language:Translation:GoogleApiKey — chức năng dịch sẽ báo lỗi 503.");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
