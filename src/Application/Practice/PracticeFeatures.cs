using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.Language;
using AppEng.Domain.Language;
using Microsoft.Extensions.Logging;

namespace AppEng.Application.Practice;

public enum PracticeType
{
    /// <summary>Điền từ vào chỗ trống trong câu ví dụ.</summary>
    Cloze = 0,
    /// <summary>Đặt câu với từ đã học.</summary>
    Sentence = 1,
    /// <summary>Dịch câu ví dụ từ tiếng Việt sang tiếng Anh.</summary>
    Translation = 2,
}

/// <summary>
/// Một bài tập. <see cref="Prompt"/>: câu có chỗ trống (Cloze), từ cần dùng (Sentence) hoặc câu tiếng Việt (Translation).
/// <see cref="Answer"/> chỉ có ở Cloze (app tự chấm); hai loại còn lại chấm ở server.
/// </summary>
public record PracticeExerciseDto(
    Guid WordId,
    PracticeType Type,
    string Term,
    string Meaning,
    string Prompt,
    int? ExampleIndex,
    string? Answer);

[Authorize(Permission = Permissions.Language.Use)]
public record GetPracticeExercisesQuery(PracticeType Type, int Count = 10) : IRequest<IReadOnlyList<PracticeExerciseDto>>;

public class GetPracticeExercisesQueryValidator : AbstractValidator<GetPracticeExercisesQuery>
{
    public GetPracticeExercisesQueryValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Count).InclusiveBetween(1, 30);
    }
}

public class GetPracticeExercisesQueryHandler(
    IApplicationDbContext db,
    ITranslationProvider translator,
    ILogger<GetPracticeExercisesQueryHandler> logger) : IRequestHandler<GetPracticeExercisesQuery, IReadOnlyList<PracticeExerciseDto>>
{
    public const string Blank = "_____";
    private const int CandidateLimit = 500;

    public async ValueTask<IReadOnlyList<PracticeExerciseDto>> Handle(GetPracticeExercisesQuery request, CancellationToken cancellationToken)
    {
        // Ưu tiên từ đã bắt đầu học (đã gặp ít nhất một lần), sau đó tới từ mới; trong mỗi nhóm xáo trộn.
        var words = await db.Words
            .AsNoTracking()
            .OrderByDescending(w => w.Created)
            .Take(CandidateLimit)
            .Select(w => new Candidate(w.Id, w.Term, w.Meaning, w.PartOfSpeech, w.Examples, w.Cards.Any(c => c.State != CardState.New)))
            .ToListAsync(cancellationToken);

        var ordered = words
            .OrderByDescending(w => w.Started)
            .ThenBy(_ => Random.Shared.Next())
            .ToList();

        return request.Type switch
        {
            PracticeType.Cloze => BuildCloze(ordered, request.Count),
            PracticeType.Sentence => ordered.Take(request.Count)
                .Select(w => new PracticeExerciseDto(w.Id, PracticeType.Sentence, w.Term, w.Meaning, w.Term, null, null))
                .ToList(),
            PracticeType.Translation => await BuildTranslationAsync(ordered, request.Count, cancellationToken),
            _ => [],
        };
    }

    private static List<PracticeExerciseDto> BuildCloze(IEnumerable<Candidate> words, int count)
    {
        var result = new List<PracticeExerciseDto>();
        foreach (var w in words)
        {
            foreach (var (example, index) in Shuffled(w.Examples))
            {
                if (WordForms.Find(w.Term, example.Text, w.PartOfSpeech) is not { } match) continue;
                var prompt = example.Text[..match.Index] + Blank + example.Text[(match.Index + match.Length)..];
                var answer = example.Text.Substring(match.Index, match.Length);
                result.Add(new PracticeExerciseDto(w.Id, PracticeType.Cloze, w.Term, w.Meaning, prompt, index, answer));
                break;
            }
            if (result.Count == count) break;
        }
        return result;
    }

    private async Task<List<PracticeExerciseDto>> BuildTranslationAsync(IEnumerable<Candidate> words, int count, CancellationToken cancellationToken)
    {
        var picked = new List<(Candidate Word, WordExample Example, int Index)>();
        foreach (var w in words)
        {
            var usable = Shuffled(w.Examples).Where(e => e.Example.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 3).ToList();
            if (usable.Count == 0) continue;
            // Ưu tiên câu đã có bản dịch do người dùng nhập (chính xác hơn dịch máy).
            var (example, index) = usable.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e.Example.Translation), usable[0]);
            picked.Add((w, example, index));
            if (picked.Count == count) break;
        }

        var needMachine = picked.Where(p => string.IsNullOrWhiteSpace(p.Example.Translation)).Select(p => p.Example.Text).Distinct().ToList();
        var machine = new Dictionary<string, string>();
        if (needMachine.Count > 0)
        {
            try
            {
                var translated = await translator.TranslateAsync(needMachine, LanguageCodes.English, LanguageCodes.Vietnamese, cancellationToken);
                for (var i = 0; i < needMachine.Count; i++) machine[needMachine[i]] = translated[i];
            }
            catch (ExternalServiceException ex)
            {
                // Không có câu nào dùng được nếu thiếu bản dịch → báo lỗi dịch vụ cho người dùng biết.
                if (picked.All(p => string.IsNullOrWhiteSpace(p.Example.Translation))) throw;
                logger.LogWarning(ex, "Translation unavailable; using only user-provided translations");
            }
        }

        return picked
            .Select(p => (p, Prompt: string.IsNullOrWhiteSpace(p.Example.Translation) ? machine.GetValueOrDefault(p.Example.Text) : p.Example.Translation))
            .Where(x => !string.IsNullOrWhiteSpace(x.Prompt))
            .Select(x => new PracticeExerciseDto(x.p.Word.Id, PracticeType.Translation, x.p.Word.Term, x.p.Word.Meaning, x.Prompt!, x.p.Index, null))
            .ToList();
    }

    private static IEnumerable<(WordExample Example, int Index)> Shuffled(List<WordExample> examples)
        => examples.Select((e, i) => (e, i)).OrderBy(_ => Random.Shared.Next());

    private sealed record Candidate(Guid Id, string Term, string Meaning, PartOfSpeech PartOfSpeech, List<WordExample> Examples, bool Started);
}

/// <summary>Kết quả chấm câu tự đặt. <see cref="UsedForm"/>: dạng của từ tìm thấy trong câu.</summary>
public record SentenceCheckDto(
    int Score,
    bool UsesWord,
    string? UsedForm,
    bool GrammarChecked,
    IReadOnlyList<GrammarIssueDto> Issues,
    string? Example);

[Authorize(Permission = Permissions.Language.Use)]
public record CheckSentenceCommand(Guid WordId, string Sentence) : IRequest<SentenceCheckDto>;

public class CheckSentenceCommandValidator : AbstractValidator<CheckSentenceCommand>
{
    public CheckSentenceCommandValidator()
    {
        RuleFor(x => x.WordId).NotEmpty();
        RuleFor(x => x.Sentence).NotEmpty().MaximumLength(500);
    }
}

public class CheckSentenceCommandHandler(IApplicationDbContext db, IGrammarChecker checker, ILogger<CheckSentenceCommandHandler> logger)
    : IRequestHandler<CheckSentenceCommand, SentenceCheckDto>
{
    public async ValueTask<SentenceCheckDto> Handle(CheckSentenceCommand request, CancellationToken cancellationToken)
    {
        var word = await db.Words.AsNoTracking().FirstOrDefaultAsync(w => w.Id == request.WordId, cancellationToken);
        Guard.Against.NotFound(request.WordId, word);

        var sentence = request.Sentence.Trim();
        var match = WordForms.Find(word.Term, sentence, word.PartOfSpeech);
        var (issues, checkedOk) = await PracticeGrammar.TryCheckAsync(checker, sentence, logger, cancellationToken);

        return new SentenceCheckDto(
            Score: PracticeScoring.Sentence(match is not null, issues),
            UsesWord: match is not null,
            UsedForm: match is { } m ? sentence.Substring(m.Index, m.Length) : null,
            GrammarChecked: checkedOk,
            Issues: issues.ToDtos(),
            Example: word.Examples.FirstOrDefault()?.Text);
    }
}

/// <summary>
/// Kết quả chấm bài dịch. <see cref="Similarity"/> (0..1) đo độ trùng từ với câu mẫu,
/// không đánh giá nghĩa — câu diễn đạt khác nhưng đúng vẫn có thể bị điểm thấp.
/// </summary>
public record TranslationCheckDto(
    int Score,
    double Similarity,
    bool UsesWord,
    string Reference,
    bool GrammarChecked,
    IReadOnlyList<GrammarIssueDto> Issues);

[Authorize(Permission = Permissions.Language.Use)]
public record CheckTranslationCommand(Guid WordId, int ExampleIndex, string Answer) : IRequest<TranslationCheckDto>;

public class CheckTranslationCommandValidator : AbstractValidator<CheckTranslationCommand>
{
    public CheckTranslationCommandValidator()
    {
        RuleFor(x => x.WordId).NotEmpty();
        RuleFor(x => x.ExampleIndex).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Answer).NotEmpty().MaximumLength(1000);
    }
}

public class CheckTranslationCommandHandler(IApplicationDbContext db, IGrammarChecker checker, ILogger<CheckTranslationCommandHandler> logger)
    : IRequestHandler<CheckTranslationCommand, TranslationCheckDto>
{
    public async ValueTask<TranslationCheckDto> Handle(CheckTranslationCommand request, CancellationToken cancellationToken)
    {
        var word = await db.Words.AsNoTracking().FirstOrDefaultAsync(w => w.Id == request.WordId, cancellationToken);
        Guard.Against.NotFound(request.WordId, word);
        if (request.ExampleIndex >= word.Examples.Count)
            throw new NotFoundException(request.ExampleIndex.ToString(), "example");

        var reference = word.Examples[request.ExampleIndex].Text;
        var answer = request.Answer.Trim();
        var similarity = TextSimilarity.Score(answer, reference);
        var (issues, checkedOk) = await PracticeGrammar.TryCheckAsync(checker, answer, logger, cancellationToken);

        return new TranslationCheckDto(
            Score: PracticeScoring.Translation(similarity, issues),
            Similarity: Math.Round(similarity, 3),
            UsesWord: WordForms.Contains(word.Term, answer, word.PartOfSpeech),
            Reference: reference,
            GrammarChecked: checkedOk,
            Issues: issues.ToDtos());
    }
}

/// <summary>Quy tắc chấm điểm (0..100), tách riêng để dễ test và chỉnh.</summary>
public static class PracticeScoring
{
    public static int Penalty(GrammarIssueKind kind) => kind switch
    {
        GrammarIssueKind.Grammar => 25,
        GrammarIssueKind.Spelling => 20,
        GrammarIssueKind.Punctuation => 5,
        _ => 0,
    };

    /// <summary>Không dùng từ cần luyện → 0. Có dùng: 100 trừ lỗi, tối thiểu 10.</summary>
    public static int Sentence(bool usesWord, IReadOnlyList<GrammarIssue> issues)
        => usesWord ? Math.Max(10, 100 - issues.Sum(i => Penalty(i.Kind))) : 0;

    /// <summary>Độ trùng với câu mẫu (gần như trùng khớp = 100), trừ một nửa mức phạt lỗi.</summary>
    public static int Translation(double similarity, IReadOnlyList<GrammarIssue> issues)
    {
        var baseScore = similarity >= 0.95 ? 100 : (int)Math.Round(similarity * 100);
        return Math.Clamp(baseScore - issues.Sum(i => Penalty(i.Kind)) / 2, 0, 100);
    }
}

internal static class PracticeGrammar
{
    /// <summary>Dịch vụ ngữ pháp lỗi thì vẫn chấm phần còn lại (GrammarChecked = false).</summary>
    public static async Task<(IReadOnlyList<GrammarIssue> Issues, bool Checked)> TryCheckAsync(
        IGrammarChecker checker, string text, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            return (await checker.CheckAsync(text, cancellationToken), true);
        }
        catch (ExternalServiceException ex)
        {
            logger.LogWarning(ex, "Grammar check unavailable");
            return ([], false);
        }
    }
}
