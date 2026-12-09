namespace AppEng.Domain.Entities;

/// <summary>Cấu hình học của từng user. Chưa có bản ghi thì dùng giá trị mặc định.</summary>
public class UserSettings : IUserOwned
{
    public const string DefaultTimeZone = "Asia/Ho_Chi_Minh";

    public string UserId { get; set; } = string.Empty;

    /// <summary>Múi giờ IANA, ví dụ "Asia/Ho_Chi_Minh".</summary>
    public string TimeZone { get; set; } = DefaultTimeZone;

    /// <summary>Giờ bắt đầu một "ngày học" (mặc định 4h sáng, giống Anki).</summary>
    public int DayStartHour { get; set; } = 4;

    public int NewCardsPerDay { get; set; } = 10;

    public int MaxReviewsPerDay { get; set; } = 200;

    /// <summary>Giờ nhắc ôn (app tự đặt thông báo trên máy).</summary>
    public TimeOnly? ReminderTime { get; set; }
}
