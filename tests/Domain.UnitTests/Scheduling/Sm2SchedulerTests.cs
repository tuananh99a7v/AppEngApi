using AppEng.Domain.Enums;
using AppEng.Domain.Scheduling;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Domain.UnitTests.Scheduling;

public class Sm2SchedulerTests
{
    // 2026-12-10 10:00 giờ VN (UTC+7) ⇒ ngày học 2026-12-10, ngày học bắt đầu 04:00 VN = 21:00Z hôm trước.
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 3, 0, 0, TimeSpan.Zero);
    private static readonly StudyCalendar Calendar = StudyCalendar.For("Asia/Ho_Chi_Minh", 4);
    private readonly Sm2Scheduler _scheduler = new();

    private static CardSchedule NewCard() => new(CardState.New, Now, 0, 2.5, 0, 0);

    private static CardSchedule ReviewCard(int interval, int reps, double ease = 2.5, int lapses = 0)
        => new(CardState.Review, Now, interval, ease, reps, lapses);

    private CardSchedule Next(CardSchedule card, ReviewRating rating, int seed = 42) => _scheduler.Next(card, rating, Now, Calendar, seed);

    private static DateTimeOffset StudyDayStart(int daysFromToday) => new DateTimeOffset(2026, 12, 9, 21, 0, 0, TimeSpan.Zero).AddDays(daysFromToday);

    [Test]
    public void NewCard_Again_StaysInLearningAndComesBackIn10Minutes()
    {
        var next = Next(NewCard(), ReviewRating.Again);

        next.State.ShouldBe(CardState.Learning);
        next.Due.ShouldBe(Now.AddMinutes(10));
        next.IntervalDays.ShouldBe(0);
        next.Repetitions.ShouldBe(0);
        next.EaseFactor.ShouldBe(2.5);
        next.Lapses.ShouldBe(0);
    }

    [TestCase(ReviewRating.Hard, 1)]
    [TestCase(ReviewRating.Good, 1)]
    [TestCase(ReviewRating.Easy, 4)]
    public void NewCard_Success_GraduatesWithFirstInterval(ReviewRating rating, int expectedDays)
    {
        var next = Next(NewCard(), rating);

        next.State.ShouldBe(CardState.Review);
        next.IntervalDays.ShouldBe(expectedDays);
        next.Repetitions.ShouldBe(1);
        next.EaseFactor.ShouldBe(2.5, "ease chỉ đổi khi thẻ đã ở trạng thái Review");
        next.Due.ShouldBe(StudyDayStart(expectedDays));
    }

    [TestCase(ReviewRating.Hard, 3, 2.35)]
    [TestCase(ReviewRating.Good, 6, 2.5)]
    [TestCase(ReviewRating.Easy, 8, 2.65)]
    public void SecondReview_UsesSm2SecondInterval(ReviewRating rating, int expectedDays, double expectedEase)
    {
        var next = Next(ReviewCard(interval: 1, reps: 1), rating);

        // Khoảng ≥ 7 ngày được xê dịch ±5% (tối thiểu ±1 ngày).
        var fuzz = expectedDays >= 7 ? 1 : 0;
        next.IntervalDays.ShouldBeInRange(expectedDays - fuzz, expectedDays + fuzz);
        next.EaseFactor.ShouldBe(expectedEase);
        next.Repetitions.ShouldBe(2);
    }

    [Test]
    public void LaterReview_Good_MultipliesIntervalByEase_WithSmallFuzz()
    {
        var next = Next(ReviewCard(interval: 6, reps: 2), ReviewRating.Good);

        next.IntervalDays.ShouldBeInRange(14, 16); // 6 × 2.5 = 15, ±5%
        next.Due.ShouldBe(StudyDayStart(next.IntervalDays));
    }

    [Test]
    public void ReviewCard_Again_IsALapse()
    {
        var next = Next(ReviewCard(interval: 20, reps: 5, ease: 2.5, lapses: 1), ReviewRating.Again);

        next.State.ShouldBe(CardState.Relearning);
        next.Lapses.ShouldBe(2);
        next.EaseFactor.ShouldBe(2.3);
        next.Repetitions.ShouldBe(0);
        next.Due.ShouldBe(Now.AddMinutes(10));
    }

    [Test]
    public void Relearning_Good_ReturnsToReviewWithOneDay()
    {
        var relearning = new CardSchedule(CardState.Relearning, Now, 0, 2.3, 0, 2);

        var next = Next(relearning, ReviewRating.Good);

        next.State.ShouldBe(CardState.Review);
        next.IntervalDays.ShouldBe(1);
        next.EaseFactor.ShouldBe(2.3);
        next.Lapses.ShouldBe(2);
    }

    [TestCase(ReviewRating.Hard)]
    [TestCase(ReviewRating.Again)]
    public void EaseNeverDropsBelowMinimum(ReviewRating rating)
        => Next(ReviewCard(interval: 10, reps: 4, ease: 1.3), rating).EaseFactor.ShouldBe(Sm2Scheduler.MinEase);

    [Test]
    public void ButtonsAreStrictlyOrdered_WhenEaseIsLow()
    {
        var card = ReviewCard(interval: 3, reps: 3, ease: 1.3);

        var hard = Next(card, ReviewRating.Hard).IntervalDays;
        var good = Next(card, ReviewRating.Good).IntervalDays;
        var easy = Next(card, ReviewRating.Easy).IntervalDays;

        hard.ShouldBeGreaterThan(card.IntervalDays);
        good.ShouldBeGreaterThan(hard);
        easy.ShouldBeGreaterThan(good);
    }

    [Test]
    public void SameSeed_GivesSameResult_SoPreviewMatchesActual()
    {
        var card = ReviewCard(interval: 40, reps: 6);

        Next(card, ReviewRating.Good, seed: 7).ShouldBe(Next(card, ReviewRating.Good, seed: 7));
    }

    [Test]
    public void IntervalIsCapped()
        => Next(ReviewCard(interval: 30_000, reps: 20), ReviewRating.Easy).IntervalDays.ShouldBe(Sm2Scheduler.MaxIntervalDays);

    [Test]
    public void PreviewMinutes_ReportsEachButton()
    {
        var preview = Sm2Scheduler.PreviewMinutes(_scheduler, NewCard(), Now, Calendar, 42);

        preview[ReviewRating.Again].ShouldBe(10);
        preview[ReviewRating.Good].ShouldBe(24 * 60);
        preview[ReviewRating.Easy].ShouldBe(4 * 24 * 60);
    }
}
