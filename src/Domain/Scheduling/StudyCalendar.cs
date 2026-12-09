namespace AppEng.Domain.Scheduling;

/// <summary>
/// "Ngày học" của user: theo múi giờ riêng và bắt đầu lúc <c>dayStartHour</c> (mặc định 4h sáng, giống Anki),
/// nên ôn lúc 1h sáng vẫn tính cho hôm trước. Mọi phép tính "hôm nay", hạn ôn, streak đều đi qua lớp này.
/// </summary>
public sealed class StudyCalendar
{
    private readonly TimeZoneInfo _timeZone;
    private readonly int _dayStartHour;

    public StudyCalendar(TimeZoneInfo timeZone, int dayStartHour)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dayStartHour);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dayStartHour, 23);

        _timeZone = timeZone;
        _dayStartHour = dayStartHour;
    }

    /// <summary>Tạo từ id múi giờ IANA (ví dụ "Asia/Ho_Chi_Minh").</summary>
    public static StudyCalendar For(string timeZoneId, int dayStartHour)
        => new(TimeZoneInfo.FindSystemTimeZoneById(timeZoneId), dayStartHour);

    public static bool IsValidTimeZone(string timeZoneId)
        => TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _);

    /// <summary>Ngày học chứa thời điểm <paramref name="instant"/>.</summary>
    public DateOnly DateOf(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, _timeZone).DateTime;
        return DateOnly.FromDateTime(local.AddHours(-_dayStartHour));
    }

    /// <summary>Thời điểm (UTC) bắt đầu ngày học <paramref name="date"/>.</summary>
    public DateTimeOffset StartOf(DateOnly date)
    {
        var local = date.ToDateTime(new TimeOnly(_dayStartHour, 0), DateTimeKind.Unspecified);

        // Giờ không tồn tại khi chuyển giờ mùa hè: lùi tới giờ hợp lệ kế tiếp.
        while (_timeZone.IsInvalidTime(local))
        {
            local = local.AddMinutes(30);
        }

        return new DateTimeOffset(local, _timeZone.GetUtcOffset(local)).ToUniversalTime();
    }

    /// <summary>Khoảng [bắt đầu, kết thúc) của ngày học.</summary>
    public (DateTimeOffset Start, DateTimeOffset End) RangeOf(DateOnly date) => (StartOf(date), StartOf(date.AddDays(1)));
}
