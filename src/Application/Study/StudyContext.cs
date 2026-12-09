using AppEng.Application.Common.Interfaces;
using AppEng.Domain.Entities;
using AppEng.Domain.Scheduling;

namespace AppEng.Application.Study;

/// <summary>Cấu hình học + "hôm nay" của user đang đăng nhập.</summary>
public sealed record StudyContext(UserSettings Settings, StudyCalendar Calendar, DateTimeOffset Now, DateOnly Today)
{
    public DateTimeOffset DayEnd => Calendar.StartOf(Today.AddDays(1));
}

public record ReviewCountsDto(int Due, int New, int ReviewedToday);

public static class StudyContextExtensions
{
    /// <summary>Cấu hình của user; chưa có thì trả bản mặc định (không lưu).</summary>
    public static async Task<UserSettings> GetSettingsAsync(this IApplicationDbContext db, CancellationToken cancellationToken)
        => await db.UserSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken) ?? new UserSettings();

    public static async Task<StudyContext> GetStudyContextAsync(this IApplicationDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        var settings = await db.GetSettingsAsync(cancellationToken);
        var calendar = StudyCalendar.For(settings.TimeZone, settings.DayStartHour);
        var now = time.GetUtcNow();

        return new StudyContext(settings, calendar, now, calendar.DateOf(now));
    }

    /// <summary>
    /// Số thẻ còn phải ôn hôm nay (đã trừ phần đã làm, theo giới hạn trong cấu hình).
    /// </summary>
    public static async Task<ReviewCountsDto> GetReviewCountsAsync(this IApplicationDbContext db, StudyContext study, CancellationToken cancellationToken)
    {
        var today = study.Today;
        var dayEnd = study.DayEnd;

        var reviewedToday = await db.ReviewLogs.CountAsync(l => l.StudyDate == today, cancellationToken);
        var reviewsDone = await db.ReviewLogs.CountAsync(l => l.StudyDate == today && l.StateBefore != CardState.New, cancellationToken);
        var newDone = await db.ReviewLogs
            .Where(l => l.StudyDate == today && l.StateBefore == CardState.New)
            .Select(l => l.CardId)
            .Distinct()
            .CountAsync(cancellationToken);

        var due = await db.ReviewCards.CountAsync(c => c.State != CardState.New && c.Due < dayEnd, cancellationToken);
        var available = await db.ReviewCards.CountAsync(c => c.State == CardState.New, cancellationToken);

        return new ReviewCountsDto(
            Due: Math.Min(due, Math.Max(0, study.Settings.MaxReviewsPerDay - reviewsDone)),
            New: Math.Min(available, Math.Max(0, study.Settings.NewCardsPerDay - newDone)),
            ReviewedToday: reviewedToday);
    }
}
