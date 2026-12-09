namespace AppEng.Infrastructure.Language;

/// <summary>Cấu hình section "Language". Đổi nhà cung cấp chỉ cần sửa cấu hình, không đổi code nghiệp vụ.</summary>
public class LanguageOptions
{
    public const string SectionName = "Language";

    public DictionarySettings Dictionary { get; set; } = new();

    public TranslationSettings Translation { get; set; } = new();

    public GrammarSettings Grammar { get; set; } = new();

    /// <summary>Số ngày giữ kết quả tra từ / dịch trong cache (bảng LookupCache).</summary>
    public int CacheDays { get; set; } = 30;

    public class DictionarySettings
    {
        /// <summary>"FreeDictionary" hoặc "None".</summary>
        public string Provider { get; set; } = TranslationProviders.FreeDictionary;

        public string BaseUrl { get; set; } = "https://api.dictionaryapi.dev/api/v2/entries/en/";
    }

    public class TranslationSettings
    {
        /// <summary>"Google", "MyMemory" hoặc "None".</summary>
        public string Provider { get; set; } = TranslationProviders.Google;

        /// <summary>API key Google Cloud Translation (Basic v2). Đặt qua user-secrets / biến môi trường.</summary>
        public string? GoogleApiKey { get; set; }

        public string GoogleBaseUrl { get; set; } = "https://translation.googleapis.com/language/translate/v2";

        /// <summary>Email liên hệ gửi kèm request MyMemory để có hạn mức cao hơn (tuỳ chọn).</summary>
        public string? MyMemoryEmail { get; set; }

        public string MyMemoryBaseUrl { get; set; } = "https://api.mymemory.translated.net/get";
    }

    public class GrammarSettings
    {
        /// <summary>"LanguageTool" hoặc "None".</summary>
        public string Provider { get; set; } = TranslationProviders.LanguageTool;

        /// <summary>API công khai hoặc server LanguageTool tự host (ví dụ http://localhost:8081/v2/).</summary>
        public string BaseUrl { get; set; } = "https://api.languagetool.org/v2/";

        public string Language { get; set; } = "en-US";

        /// <summary>Tài khoản LanguageTool Premium (tuỳ chọn).</summary>
        public string? Username { get; set; }

        public string? ApiKey { get; set; }
    }
}

public static class TranslationProviders
{
    public const string None = "None";
    public const string Google = "Google";
    public const string MyMemory = "MyMemory";
    public const string FreeDictionary = "FreeDictionary";
    public const string LanguageTool = "LanguageTool";
}
