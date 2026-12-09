using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Study;

namespace AppEng.Application.Words;

public record ExampleDto(string Text, string? Translation);

public record WordListItemDto(
    Guid Id,
    string Term,
    string? Ipa,
    PartOfSpeech PartOfSpeech,
    string Meaning,
    IReadOnlyList<string> Tags,
    LearningStatus Status,
    DateTimeOffset? Due,
    DateTimeOffset Created);

public record WordDto(
    Guid Id,
    string Term,
    string? Ipa,
    PartOfSpeech PartOfSpeech,
    string Meaning,
    IReadOnlyList<ExampleDto> Examples,
    string? Note,
    string? AudioUrl,
    IReadOnlyList<string> Tags,
    LearningStatus Status,
    DateTimeOffset? Due,
    int IntervalDays,
    int Lapses,
    DateTimeOffset Created,
    DateTimeOffset LastModified);

/// <summary>Dữ liệu nhập của một từ (dùng chung cho thêm và sửa).</summary>
public interface IWordInput
{
    string Term { get; }
    string Meaning { get; }
    PartOfSpeech PartOfSpeech { get; }
    string? Ipa { get; }
    IReadOnlyList<ExampleDto>? Examples { get; }
    string? Note { get; }
    string? AudioUrl { get; }
    IReadOnlyList<string>? Tags { get; }
}

public abstract class WordInputValidator<T> : AbstractValidator<T> where T : IWordInput
{
    protected WordInputValidator()
    {
        RuleFor(x => x.Term).NotEmpty().MaximumLength(Word.TermMaxLength);
        RuleFor(x => x.Meaning).NotEmpty().MaximumLength(Word.MeaningMaxLength);
        RuleFor(x => x.PartOfSpeech).IsInEnum();
        RuleFor(x => x.Ipa).MaximumLength(200);
        RuleFor(x => x.Note).MaximumLength(4000);
        RuleFor(x => x.AudioUrl)
            .MaximumLength(500)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            .When(x => !string.IsNullOrWhiteSpace(x.AudioUrl))
            .WithMessage("'{PropertyName}' phải là URL http(s).");
        RuleFor(x => x.Examples).Must(e => e is null || e.Count <= 10).WithMessage("Tối đa 10 câu ví dụ.");
        RuleForEach(x => x.Examples).ChildRules(example =>
        {
            example.RuleFor(e => e.Text).NotEmpty().MaximumLength(500);
            example.RuleFor(e => e.Translation).MaximumLength(500);
        });
        RuleFor(x => x.Tags).Must(t => t is null || t.Count <= 20).WithMessage("Tối đa 20 tag.");
        RuleForEach(x => x.Tags).NotEmpty().MaximumLength(Tag.NameMaxLength);
    }
}

internal static class WordMapping
{
    public static void ApplyInput(this Word word, IWordInput input)
    {
        word.SetContent(input.Term, input.Meaning);
        word.PartOfSpeech = input.PartOfSpeech;
        word.Ipa = Clean(input.Ipa);
        word.Note = Clean(input.Note);
        word.AudioUrl = Clean(input.AudioUrl);
        word.Examples = (input.Examples ?? [])
            .Select(e => new WordExample { Text = e.Text.Trim(), Translation = Clean(e.Translation) })
            .ToList();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

internal static class DuplicateWordCheck
{
    public static async Task EnsureUniqueAsync(IApplicationDbContext db, IWordInput input, Guid? excludeId, CancellationToken cancellationToken)
    {
        var key = TextNormalizer.Key(input.Term);
        var exists = await db.Words.AnyAsync(
            w => w.TermNormalized == key && w.PartOfSpeech == input.PartOfSpeech && w.Id != excludeId,
            cancellationToken);

        if (exists)
        {
            throw new ConflictException($"Từ '{input.Term.Trim()}' ({input.PartOfSpeech}) đã có trong kho của bạn.");
        }
    }
}
