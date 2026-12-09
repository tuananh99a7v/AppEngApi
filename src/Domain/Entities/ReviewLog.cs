namespace AppEng.Domain.Entities;

/// <summary>
/// Một lượt ôn. Lưu trạng thái trước/sau để thống kê, hoàn tác và huấn luyện FSRS sau này.
/// </summary>
public class ReviewLog : IUserOwned
{
    public long Id { get; set; }

    /// <summary>Do app sinh ra; gửi lại cùng giá trị không bị tính hai lần.</summary>
    public Guid ClientReviewId { get; set; }

    public Guid CardId { get; set; }

    public ReviewCard Card { get; set; } = null!;

    public string UserId { get; set; } = string.Empty;

    public DateTimeOffset ReviewedAt { get; set; }

    /// <summary>Ngày học (theo múi giờ và giờ bắt đầu ngày của user lúc ôn).</summary>
    public DateOnly StudyDate { get; set; }

    public ReviewRating Rating { get; set; }

    public ReviewMode Mode { get; set; }

    public int DurationMs { get; set; }

    /// <summary>Câu trả lời user gõ (kiểu gõ từ / nghe rồi viết).</summary>
    public string? Answer { get; set; }

    public CardState StateBefore { get; set; }

    public int IntervalBefore { get; set; }

    public double EaseBefore { get; set; }

    public CardState StateAfter { get; set; }

    public int IntervalAfter { get; set; }

    public double EaseAfter { get; set; }

    public DateTimeOffset DueAfter { get; set; }
}
