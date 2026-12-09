using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.Study;

namespace AppEng.Application.Stats;

public record StatsSummaryDto(
    int TotalWords,
    int NewWords,
    int LearningWords,
    int ReviewWords,
    int MatureWords,
    int DueToday,
    int NewAvailableToday,
    int ReviewedToday,
    bool StudiedToday,
    int CurrentStreak,
    int LongestStreak);

public record DailyStatDto(DateOnly Date, int Reviews, int Correct, int NewCardsStudied, int WordsAdded);

[Authorize(Permission = Permissions.Vocabulary.View)]
public record GetStatsSummaryQuery : IRequest<StatsSummaryDto>;

public class GetStatsSummaryQueryHandler(IApplicationDbContext db, TimeProvider time) : IRequestHandler<GetStatsSummaryQuery, StatsSummaryDto>
{
    public async ValueTask<StatsSummaryDto> Handle(GetStatsSummaryQuery request, CancellationToken cancellationToken)
    {
        var study = await db.GetStudyContextAsync(time, cancellationToken);
        var counts = await db.GetReviewCountsAsync(study, cancellationToken);

        var byState = await db.ReviewCards
            .GroupBy(c => new { c.State, Mature = c.IntervalDays >= ReviewCard.MatureIntervalDays })
            .Select(g => new { g.Key.State, g.Key.Mature, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var studyDates = await db.ReviewLogs
            .Select(l => l.StudyDate)
            .Distinct()
            .OrderByDescending(d => d)
            .ToListAsync(cancellationToken);

        var (current, longest) = Streaks.Calculate(studyDates, study.Today);

        return new StatsSummaryDto(
            TotalWords: await db.Words.CountAsync(cancellationToken),
            NewWords: byState.Where(x => x.State == CardState.New).Sum(x => x.Count),
            LearningWords: byState.Where(x => x.State is CardState.Learning or CardState.Relearning).Sum(x => x.Count),
            ReviewWords: byState.Where(x => x.State == CardState.Review && !x.Mature).Sum(x => x.Count),
            MatureWords: byState.Where(x => x.State == CardState.Review && x.Mature).Sum(x => x.Count),
            DueToday: counts.Due,
            NewAvailableToday: counts.New,
            ReviewedToday: counts.ReviewedToday,
            StudiedToday: studyDates.FirstOrDefault() == study.Today,
            CurrentStreak: current,
            LongestStreak: longest);
    }
}

/// <summary>Số liệu theo từng ngày học (mặc định 30 ngày gần nhất, tối đa 366 ngày).</summary>
[Authorize(Permission = Permissions.Vocabulary.View)]
public record GetDailyStatsQuery(DateOnly? From = null, DateOnly? To = null) : IRequest<IReadOnlyList<DailyStatDto>>;

public class GetDailyStatsQueryHandler(IApplicationDbContext db, TimeProvider time) : IRequestHandler<GetDailyStatsQuery, IReadOnlyList<DailyStatDto>>
{
    public async ValueTask<IReadOnlyList<DailyStatDto>> Handle(GetDailyStatsQuery request, CancellationToken cancellationToken)
    {
        var study = await db.GetStudyContextAsync(time, cancellationToken);
        var to = request.To ?? study.Today;
        var from = request.From ?? to.AddDays(-29);

        if (from > to) (from, to) = (to, from);
        if (to.DayNumber - from.DayNumber > 365) from = to.AddDays(-365);

        var reviews = await db.ReviewLogs
            .Where(l => l.StudyDate >= from && l.StudyDate <= to)
            .GroupBy(l => l.StudyDate)
            .Select(g => new
            {
                Date = g.Key,
                Reviews = g.Count(),
                Correct = g.Count(l => l.Rating != ReviewRating.Again),
                NewCards = g.Where(l => l.StateBefore == CardState.New).Select(l => l.CardId).Distinct().Count(),
            })
            .ToListAsync(cancellationToken);

        var (start, _) = study.Calendar.RangeOf(from);
        var end = study.Calendar.StartOf(to.AddDays(1));
        var added = (await db.Words
                .Where(w => w.Created >= start && w.Created < end)
                .Select(w => w.Created)
                .ToListAsync(cancellationToken))
            .GroupBy(study.Calendar.DateOf)
            .ToDictionary(g => g.Key, g => g.Count());

        var byDate = reviews.ToDictionary(r => r.Date);

        return Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
            .Select(i => from.AddDays(i))
            .Select(date => byDate.TryGetValue(date, out var r)
                ? new DailyStatDto(date, r.Reviews, r.Correct, r.NewCards, added.GetValueOrDefault(date))
                : new DailyStatDto(date, 0, 0, 0, added.GetValueOrDefault(date)))
            .ToList();
    }
}

public static class Streaks
{
    /// <summary>
    /// Streak hiện tại: số ngày học liên tiếp tính tới hôm nay. Hôm nay chưa học thì vẫn tính tới hôm qua
    /// (streak chỉ mất khi trọn một ngày không học).
    /// </summary>
    /// <param name="studyDatesDescending">Các ngày có ôn, không trùng, sắp giảm dần.</param>
    public static (int Current, int Longest) Calculate(IReadOnlyList<DateOnly> studyDatesDescending, DateOnly today)
    {
        if (studyDatesDescending.Count == 0) return (0, 0);

        var current = 0;
        var expected = studyDatesDescending[0] == today ? today : today.AddDays(-1);
        foreach (var date in studyDatesDescending)
        {
            if (date != expected) break;
            current++;
            expected = expected.AddDays(-1);
        }

        var longest = 1;
        var run = 1;
        for (var i = 1; i < studyDatesDescending.Count; i++)
        {
            run = studyDatesDescending[i - 1].AddDays(-1) == studyDatesDescending[i] ? run + 1 : 1;
            longest = Math.Max(longest, run);
        }

        return (current, Math.Max(longest, current));
    }
}
