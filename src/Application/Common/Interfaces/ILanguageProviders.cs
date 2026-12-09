namespace AppEng.Application.Common.Interfaces;

/// <summary>Mã ngôn ngữ ISO 639-1 dùng trong hệ thống.</summary>
public static class LanguageCodes
{
    public const string English = "en";
    public const string Vietnamese = "vi";

    public static readonly IReadOnlySet<string> Supported = new HashSet<string> { English, Vietnamese };
}

/// <summary>
/// Từ điển Anh–Anh. Nhà cung cấp cụ thể (Free Dictionary, ...) nằm ở Infrastructure, chọn qua cấu hình.
/// Lỗi kết nối / hạn mức: ném <see cref="Exceptions.ExternalServiceException"/>.
/// </summary>
public interface IDictionaryProvider
{
    /// <summary>null nếu từ điển không có từ này.</summary>
    Task<DictionaryEntry?> LookupAsync(string term, CancellationToken cancellationToken);
}

public record DictionaryEntry(
    string Term,
    string? Ipa,
    string? AudioUrl,
    IReadOnlyList<DictionarySense> Senses,
    IReadOnlyList<string> Synonyms);

public record DictionarySense(PartOfSpeech PartOfSpeech, string Definition, string? Example);

/// <summary>Dịch máy (Google Cloud Translation, MyMemory, ...), chọn qua cấu hình <c>Language:Translation:Provider</c>.</summary>
public interface ITranslationProvider
{
    /// <summary>Kết quả cùng thứ tự với <paramref name="texts"/>.</summary>
    Task<IReadOnlyList<string>> TranslateAsync(IReadOnlyList<string> texts, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken);
}

/// <summary>Kiểm tra ngữ pháp / chính tả tiếng Anh (LanguageTool, ...).</summary>
public interface IGrammarChecker
{
    Task<IReadOnlyList<GrammarIssue>> CheckAsync(string text, CancellationToken cancellationToken);
}

public record GrammarIssue(
    int Offset,
    int Length,
    string Message,
    IReadOnlyList<string> Replacements,
    string RuleId,
    GrammarIssueKind Kind);

public enum GrammarIssueKind
{
    /// <summary>Sai ngữ pháp.</summary>
    Grammar = 0,
    /// <summary>Sai chính tả.</summary>
    Spelling = 1,
    /// <summary>Dấu câu, viết hoa, khoảng trắng.</summary>
    Punctuation = 2,
    /// <summary>Văn phong — gợi ý, không hẳn là sai.</summary>
    Style = 3,
}
