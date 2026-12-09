using AppEng.Application.Stats;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Application.UnitTests.Stats;

public class StreaksTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    private static DateOnly Ago(int days) => Today.AddDays(-days);

    [Test]
    public void NoHistory() => Streaks.Calculate([], Today).ShouldBe((0, 0));

    [Test]
    public void StudiedTodayAndYesterday() => Streaks.Calculate([Today, Ago(1)], Today).ShouldBe((2, 2));

    [Test]
    public void NotYetStudiedToday_StreakStillAlive() => Streaks.Calculate([Ago(1), Ago(2), Ago(3)], Today).ShouldBe((3, 3));

    [Test]
    public void MissedAWholeDay_StreakBroken() => Streaks.Calculate([Ago(2), Ago(3)], Today).ShouldBe((0, 2));

    [Test]
    public void LongestIsKeptAcrossGaps()
        => Streaks.Calculate([Today, Ago(5), Ago(6), Ago(7), Ago(8)], Today).ShouldBe((1, 4));
}
