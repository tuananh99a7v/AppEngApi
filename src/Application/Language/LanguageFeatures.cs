using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using Microsoft.Extensions.Logging;

namespace AppEng.Application.Language;

public record LookupSenseDto(PartOfSpeech PartOfSpeech, string Definition, string? DefinitionVi, string? Example);

/// <summary>
/// Kết quả tra từ. <see cref="Meaning"/> là nghĩa tiếng Việt gợi ý (dịch máy);
/// <see cref="ExistingWordId"/> có giá trị nếu từ đã nằm trong kho của user.
/// </summary>
public record WordLookupDto(
    string Term,
    string? Ipa,
    string? AudioUrl,
    string? Meaning,
    PartOfSpeech PartOfSpeech,
    IReadOnlyList<LookupSenseDto> Senses,
    IReadOnlyList<string> Synonyms,
    Guid? ExistingWordId,
    bool FoundInDictionary,
    bool Translated);

[Authorize(Permission = Permissions.Language.Use)]
public record LookupWordQuery(string Term) : IRequest<WordLookupDto>;

public class LookupWordQueryValidator : AbstractValidator<LookupWordQuery>
{
    public LookupWordQueryValidator() => RuleFor(x => x.Term).NotEmpty().MaximumLength(100);
}

public class LookupWordQueryHandler(
    IDictionaryProvider dictionary,
    ITranslationProvider translator,
    IApplicationDbContext db,
    ILogger<LookupWordQueryHandler> logger) : IRequestHandler<LookupWordQuery, WordLookupDto>
{
    private const int MaxSenses = 6;

    public async ValueTask<WordLookupDto> Handle(LookupWordQuery request, CancellationToken cancellationToken)
    {
        // Khoá (viết thường) để tra từ điển / so trùng.
        var term = TextNormalizer.Key(request.Term);

        DictionaryEntry? entry = null;
        ExternalServiceException? dictionaryError = null;
        try
        {
            entry = await dictionary.LookupAsync(term, cancellationToken);
        }
        catch (ExternalServiceException ex)
        {
            dictionaryError = ex;
            logger.LogWarning(ex, "Dictionary lookup failed for {Term}", term);
        }

        var senses = entry?.Senses.Take(MaxSenses).ToList() ?? [];
        var display = entry?.Term ?? DisplayForm(request.Term, term);

        // Dịch từ + các định nghĩa trong một lần gọi (cache theo từng câu ở Infrastructure).
        string? meaning = null;
        var definitionsVi = new string?[senses.Count];
        var translated = false;
        try
        {
            var texts = new List<string> { display };
            texts.AddRange(senses.Select(s => s.Definition));
            var result = await translator.TranslateAsync(texts, LanguageCodes.English, LanguageCodes.Vietnamese, cancellationToken);
            meaning = result[0];
            for (var i = 0; i < senses.Count; i++) definitionsVi[i] = result[i + 1];
            translated = true;
        }
        catch (ExternalServiceException ex)
        {
            // Không dịch được và cũng không có dữ liệu từ điển → báo lỗi thay vì trả kết quả rỗng.
            if (entry is null) throw dictionaryError ?? ex;
            logger.LogWarning(ex, "Translation failed for {Term}", term);
        }

        var existingId = await db.Words
            .Where(w => w.TermNormalized == term)
            .Select(w => (Guid?)w.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return new WordLookupDto(
            Term: display,
            Ipa: entry?.Ipa,
            AudioUrl: entry?.AudioUrl,
            Meaning: meaning,
            PartOfSpeech: senses.FirstOrDefault()?.PartOfSpeech ?? (term.Contains(' ') ? PartOfSpeech.Phrase : PartOfSpeech.Other),
            Senses: senses.Select((s, i) => new LookupSenseDto(s.PartOfSpeech, s.Definition, definitionsVi[i], s.Example)).ToList(),
            Synonyms: entry?.Synonyms ?? [],
            ExistingWordId: existingId,
            FoundInDictionary: entry is not null,
            Translated: translated);
    }

    /// <summary>
    /// Dạng hiển thị khi từ điển không có từ: giữ chữ hoa nếu có chữ hoa sau ký tự đầu ("NASA", "iPhone", "New York");
    /// chỉ hoa chữ đầu ("Resilient" — bàn phím điện thoại tự viết hoa) thì dùng chữ thường.
    /// </summary>
    public static string DisplayForm(string input, string key)
    {
        var collapsed = string.Join(' ', input.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Skip(1).Any(char.IsUpper) ? collapsed : key;
    }
}

public record TranslationDto(string Text, string Translation, string From, string To);

[Authorize(Permission = Permissions.Language.Use)]
public record TranslateTextQuery(string Text, string From = LanguageCodes.English, string To = LanguageCodes.Vietnamese) : IRequest<TranslationDto>;

public class TranslateTextQueryValidator : AbstractValidator<TranslateTextQuery>
{
    public TranslateTextQueryValidator()
    {
        RuleFor(x => x.Text).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.From).Must(LanguageCodes.Supported.Contains).WithMessage("Chỉ hỗ trợ 'en' và 'vi'.");
        RuleFor(x => x.To).Must(LanguageCodes.Supported.Contains).WithMessage("Chỉ hỗ trợ 'en' và 'vi'.")
            .NotEqual(x => x.From).WithMessage("Ngôn ngữ nguồn và đích phải khác nhau.");
    }
}

public class TranslateTextQueryHandler(ITranslationProvider translator) : IRequestHandler<TranslateTextQuery, TranslationDto>
{
    public async ValueTask<TranslationDto> Handle(TranslateTextQuery request, CancellationToken cancellationToken)
    {
        var text = request.Text.Trim();
        var result = await translator.TranslateAsync([text], request.From, request.To, cancellationToken);
        return new TranslationDto(text, result[0], request.From, request.To);
    }
}

public record GrammarIssueDto(int Offset, int Length, string Message, IReadOnlyList<string> Replacements, string RuleId, GrammarIssueKind Kind);

public record GrammarCheckDto(string Text, IReadOnlyList<GrammarIssueDto> Issues);

[Authorize(Permission = Permissions.Language.Use)]
public record CheckGrammarQuery(string Text) : IRequest<GrammarCheckDto>;

public class CheckGrammarQueryValidator : AbstractValidator<CheckGrammarQuery>
{
    public CheckGrammarQueryValidator() => RuleFor(x => x.Text).NotEmpty().MaximumLength(2000);
}

public class CheckGrammarQueryHandler(IGrammarChecker checker) : IRequestHandler<CheckGrammarQuery, GrammarCheckDto>
{
    public async ValueTask<GrammarCheckDto> Handle(CheckGrammarQuery request, CancellationToken cancellationToken)
    {
        var issues = await checker.CheckAsync(request.Text, cancellationToken);
        return new GrammarCheckDto(request.Text, issues.ToDtos());
    }
}

internal static class GrammarMapping
{
    public static IReadOnlyList<GrammarIssueDto> ToDtos(this IEnumerable<GrammarIssue> issues)
        => issues.Select(i => new GrammarIssueDto(i.Offset, i.Length, i.Message, i.Replacements.Take(5).ToList(), i.RuleId, i.Kind)).ToList();
}
