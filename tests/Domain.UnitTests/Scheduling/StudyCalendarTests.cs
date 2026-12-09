using AppEng.Domain.Scheduling;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Domain.UnitTests.Scheduling;

public class StudyCalendarTests
{
    private static readonly StudyCalendar Vietnam = StudyCalendar.For("Asia/Ho_Chi_Minh", 4);

    [Test]
    public void Before4AmLocal_BelongsToPreviousStudyDay()
        // 03:59 ngày 11/12 giờ VN = 20:59Z ngày 10/12
        => Vietnam.DateOf(new DateTimeOffset(2026, 12, 10, 20, 59, 0, TimeSpan.Zero)).ShouldBe(new DateOnly(2026, 12, 10));

    [Test]
    public void At4AmLocal_StartsNewStudyDay()
        => Vietnam.DateOf(new DateTimeOffset(2026, 12, 10, 21, 0, 0, TimeSpan.Zero)).ShouldBe(new DateOnly(2026, 12, 11));

    [Test]
    public void StartOf_IsDayStartHourInUserTimeZone()
        => Vietnam.StartOf(new DateOnly(2026, 12, 11)).ShouldBe(new DateTimeOffset(2026, 12, 10, 21, 0, 0, TimeSpan.Zero));

    [Test]
    public void RangeOf_CoversExactly24Hours()
    {
        var (start, end) = Vietnam.RangeOf(new DateOnly(2026, 12, 11));

        (end - start).ShouldBe(TimeSpan.FromHours(24));
    }

    [Test]
    public void MidnightStart_UsesCalendarDate()
    {
        var midnight = StudyCalendar.For("Asia/Ho_Chi_Minh", 0);

        midnight.DateOf(new DateTimeOffset(2026, 12, 10, 17, 30, 0, TimeSpan.Zero)).ShouldBe(new DateOnly(2026, 12, 11)); // 00:30 VN
    }

    [Test]
    public void ValidatesTimeZoneIds()
    {
        StudyCalendar.IsValidTimeZone("Asia/Ho_Chi_Minh").ShouldBeTrue();
        StudyCalendar.IsValidTimeZone("Mars/Olympus").ShouldBeFalse();
    }
}
