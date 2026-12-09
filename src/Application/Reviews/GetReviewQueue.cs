using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.Study;
using AppEng.Application.Words;
using AppEng.Domain.Scheduling;

namespace AppEng.Application.Reviews;

/// <summary>
/// Danh sách thẻ cần ôn hôm nay: thẻ đến hạn trước (sắp theo hạn), sau đó tới từ mới
/// (trong giới hạn NewCardsPerDay). <c>Mode = Choice</c> thì kèm 4 phương án (1 đúng + 3 nghĩa nhiễu lấy từ kho của chính user).
/// </summary>
[Authorize(Permission = Permissions.Vocabulary.View)]
public record GetReviewQueueQuery(int Limit = 20, ReviewMode Mode = ReviewMode.Flashcard) : IRequest<ReviewQueueDto>;

public class GetReviewQueueQueryValidator : AbstractValidator<GetReviewQueueQuery>
{
    public GetReviewQueueQueryValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, 100);
        RuleFor(x => x.Mode).IsInEnum();
    }
}

public class GetReviewQueueQueryHandler(IApplicationDbContext db, TimeProvider time, ISchedulingAlgorithm scheduler)
    : IRequestHandler<GetReviewQueueQuery, ReviewQueueDto>
{
    public async ValueTask<ReviewQueueDto> Handle(GetReviewQueueQuery request, CancellationToken cancellationToken)
    {
        var study = await db.GetStudyContextAsync(time, cancellationToken);
        var counts = await db.GetReviewCountsAsync(study, cancellationToken);
        var dayEnd = study.DayEnd;

        var dueCards = await db.ReviewCards
            .AsNoTracking()
            .Include(c => c.Word).ThenInclude(w => w.Tags)
            .Where(c => c.State != CardState.New && c.Due < dayEnd)
            .OrderBy(c => c.Due)
            .Take(Math.Min(request.Limit, counts.Due))
            .ToListAsync(cancellationToken);

        var newCards = await db.ReviewCards
            .AsNoTracking()
            .Include(c => c.Word).ThenInclude(w => w.Tags)
            .Where(c => c.State == CardState.New)
            .OrderBy(c => c.Created)
            .Take(Math.Min(request.Limit - dueCards.Count, counts.New))
            .ToListAsync(cancellationToken);

        var cards = dueCards.Concat(newCards).ToList();
        var distractors = request.Mode == ReviewMode.Choice
            ? await LoadDistractorPoolAsync(cards.Count, cancellationToken)
            : [];

        var dtos = cards.Select(card => ToDto(card, study, request.Mode == ReviewMode.Choice ? BuildChoices(card.Word, distractors) : null)).ToList();

        return new ReviewQueueDto(study.Today, counts, dtos);
    }

    private ReviewCardDto ToDto(ReviewCard card, StudyContext study, IReadOnlyList<string>? choices)
    {
        var preview = Sm2Scheduler.PreviewMinutes(scheduler, card.ToSchedule(), study.Now, study.Calendar, FuzzSeed.For(card));
        var word = card.Word;

        return new ReviewCardDto(
            card.Id,
            word.Id,
            LearningStatusExtensions.ToLearningStatus(card.State, card.IntervalDays),
            word.Term,
            word.Ipa,
            word.PartOfSpeech,
            word.Meaning,
            word.Examples.Select(e => new ExampleDto(e.Text, e.Translation)).ToList(),
            word.Note,
            word.AudioUrl,
            word.Tags.Select(t => t.Name).Order().ToList(),
            choices,
            new NextIntervalsDto(
                preview[ReviewRating.Again],
                preview[ReviewRating.Hard],
                preview[ReviewRating.Good],
                preview[ReviewRating.Easy]));
    }

    private async Task<List<(Guid WordId, string Meaning)>> LoadDistractorPoolAsync(int cardCount, CancellationToken cancellationToken)
    {
        var rows = await db.Words
            .AsNoTracking()
            .OrderBy(_ => EF.Functions.Random())
            .Take(cardCount * 3 + 20)
            .Select(w => new { w.Id, w.Meaning })
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.Id, r.Meaning)).ToList();
    }

    private static List<string> BuildChoices(Word word, List<(Guid WordId, string Meaning)> pool)
    {
        var correctKey = TextNormalizer.Key(word.Meaning);
        var wrong = pool
            .Where(p => p.WordId != word.Id && TextNormalizer.Key(p.Meaning) != correctKey)
            .Select(p => p.Meaning)
            .DistinctBy(TextNormalizer.Key)
            .OrderBy(_ => Random.Shared.Next())
            .Take(3);

        return wrong.Append(word.Meaning).OrderBy(_ => Random.Shared.Next()).ToList();
    }
}

internal static class FuzzSeed
{
    /// <summary>Seed cố định theo thẻ + số lần ôn, để khoảng cách xem trước khớp với kết quả thật.</summary>
    public static int For(ReviewCard card) => card.Id.GetHashCode() ^ (card.Repetitions * 7919);
}
