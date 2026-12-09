using AppEng.Domain.Scheduling;

namespace AppEng.Domain.Entities;

/// <summary>Trạng thái ôn tập của một từ theo một chiều học (thẻ).</summary>
public class ReviewCard : IUserOwned
{
    /// <summary>"Đã thuộc" = thẻ ở trạng thái Review với khoảng cách ôn từ 21 ngày trở lên.</summary>
    public const int MatureIntervalDays = 21;

    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid WordId { get; set; }

    public Word Word { get; set; } = null!;

    public string UserId { get; set; } = string.Empty;

    public CardType CardType { get; set; } = CardType.Recognition;

    public CardState State { get; set; } = CardState.New;

    public DateTimeOffset Due { get; set; }

    public int IntervalDays { get; set; }

    public double EaseFactor { get; set; } = Sm2Scheduler.InitialEase;

    public int Repetitions { get; set; }

    public int Lapses { get; set; }

    public DateTimeOffset? LastReviewedAt { get; set; }

    /// <summary>Dành cho FSRS sau này.</summary>
    public double? Stability { get; set; }

    /// <summary>Dành cho FSRS sau này.</summary>
    public double? Difficulty { get; set; }

    public DateTimeOffset Created { get; set; }

    public static ReviewCard CreateNew(DateTimeOffset now) => new()
    {
        State = CardState.New,
        Due = now,
        EaseFactor = Sm2Scheduler.InitialEase,
        Created = now,
    };

    public CardSchedule ToSchedule() => new(State, Due, IntervalDays, EaseFactor, Repetitions, Lapses);

    public void Apply(CardSchedule schedule, DateTimeOffset reviewedAt)
    {
        State = schedule.State;
        Due = schedule.Due;
        IntervalDays = schedule.IntervalDays;
        EaseFactor = schedule.EaseFactor;
        Repetitions = schedule.Repetitions;
        Lapses = schedule.Lapses;
        LastReviewedAt = reviewedAt;
    }

    public void Reset(DateTimeOffset now)
    {
        State = CardState.New;
        Due = now;
        IntervalDays = 0;
        EaseFactor = Sm2Scheduler.InitialEase;
        Repetitions = 0;
        Lapses = 0;
        LastReviewedAt = null;
        Stability = null;
        Difficulty = null;
    }
}
