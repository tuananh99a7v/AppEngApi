namespace AppEng.Domain.Scheduling;

/// <summary>Trạng thái lập lịch của một thẻ.</summary>
public readonly record struct CardSchedule(
    CardState State,
    DateTimeOffset Due,
    int IntervalDays,
    double EaseFactor,
    int Repetitions,
    int Lapses);

/// <summary>Thuật toán lặp lại ngắt quãng. MVP dùng <see cref="Sm2Scheduler"/>; có thể thay bằng FSRS sau.</summary>
public interface ISchedulingAlgorithm
{
    /// <param name="fuzzSeed">Hạt giống cho phần "xê dịch" ngẫu nhiên; cùng seed ⇒ cùng kết quả (để xem trước = kết quả thật).</param>
    CardSchedule Next(CardSchedule current, ReviewRating rating, DateTimeOffset now, StudyCalendar calendar, int fuzzSeed);
}

/// <summary>
/// SM-2, biến thể 4 nút của Anki.
/// <list type="bullet">
/// <item>Quên: ôn lại sau 10 phút, n = 0. Nếu thẻ đã thuộc (Review) thì EF −0.20 và lapses +1.</item>
/// <item>Khó: n=0 → 1 ngày; n=1 → 3 ngày; còn lại max(I+1, I×1.2). Thẻ Review: EF −0.15.</item>
/// <item>Được: n=0 → 1 ngày; n=1 → 6 ngày; còn lại I×EF.</item>
/// <item>Dễ: n=0 → 4 ngày; n=1 → 8 ngày; còn lại I×EF×1.3. Thẻ Review: EF +0.15.</item>
/// </list>
/// EF không thấp hơn 1.3. Khoảng ≥ 7 ngày được xê dịch ±5% để các từ không dồn hạn cùng một ngày.
/// Hạn ôn được làm tròn về đầu ngày học, để thẻ đến hạn ngay khi ngày mới bắt đầu.
/// </summary>
public sealed class Sm2Scheduler : ISchedulingAlgorithm
{
    public const double InitialEase = 2.5;
    public const double MinEase = 1.3;
    public const int MaxIntervalDays = 36500;
    public static readonly TimeSpan RelearnDelay = TimeSpan.FromMinutes(10);

    public CardSchedule Next(CardSchedule current, ReviewRating rating, DateTimeOffset now, StudyCalendar calendar, int fuzzSeed)
    {
        var wasReview = current.State == CardState.Review;
        var ease = current.EaseFactor;

        if (rating == ReviewRating.Again)
        {
            return current with
            {
                State = wasReview || current.State == CardState.Relearning ? CardState.Relearning : CardState.Learning,
                Due = now + RelearnDelay,
                IntervalDays = 0,
                Repetitions = 0,
                Lapses = current.Lapses + (wasReview ? 1 : 0),
                EaseFactor = wasReview ? Math.Max(MinEase, ease - 0.20) : ease,
            };
        }

        var n = current.Repetitions;
        var interval = Math.Max(current.IntervalDays, 1);

        var hard = n switch { 0 => 1, 1 => 3, _ => Math.Max(interval + 1, Round(interval * 1.2)) };
        var good = n switch { 0 => 1, 1 => 6, _ => Math.Max(hard + 1, Round(interval * ease)) };
        var easy = n switch { 0 => 4, 1 => 8, _ => Round(interval * ease * 1.3) };
        easy = Math.Max(easy, good + 1);

        var next = rating switch
        {
            ReviewRating.Hard => hard,
            ReviewRating.Good => good,
            ReviewRating.Easy => easy,
            _ => throw new ArgumentOutOfRangeException(nameof(rating), rating, null),
        };

        next = Math.Clamp(Fuzz(next, fuzzSeed), 1, MaxIntervalDays);

        var nextEase = !wasReview
            ? ease
            : rating switch
            {
                ReviewRating.Hard => Math.Max(MinEase, ease - 0.15),
                ReviewRating.Easy => ease + 0.15,
                _ => ease,
            };

        return new CardSchedule(
            CardState.Review,
            calendar.StartOf(calendar.DateOf(now).AddDays(next)),
            next,
            Math.Round(nextEase, 2),
            n + 1,
            current.Lapses);
    }

    /// <summary>Khoảng cách (phút) nếu chọn từng mức — để app hiện trên nút.</summary>
    public static IReadOnlyDictionary<ReviewRating, int> PreviewMinutes(
        ISchedulingAlgorithm algorithm, CardSchedule current, DateTimeOffset now, StudyCalendar calendar, int fuzzSeed)
        => Enum.GetValues<ReviewRating>().ToDictionary(
            r => r,
            r =>
            {
                var next = algorithm.Next(current, r, now, calendar, fuzzSeed);
                return next.IntervalDays == 0
                    ? (int)Math.Round((next.Due - now).TotalMinutes)
                    : next.IntervalDays * 24 * 60;
            });

    private static int Fuzz(int interval, int seed)
    {
        if (interval < 7) return interval;

        var delta = Math.Max(1, Round(interval * 0.05));
        return interval + new Random(seed).Next(-delta, delta + 1);
    }

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
