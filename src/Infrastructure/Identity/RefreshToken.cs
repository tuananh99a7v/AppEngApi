namespace AppEng.Infrastructure.Identity;

/// <summary>
/// Refresh token lưu dạng hash (SHA-256), không lưu token gốc.
/// Mỗi lần đăng nhập tạo một "family" (≈ một thiết bị/phiên); mỗi lần refresh sinh token mới cùng family
/// và thu hồi token cũ. Token đã thu hồi mà bị dùng lại ⇒ nghi bị đánh cắp ⇒ thu hồi cả family.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; set; }

    public string UserId { get; set; } = null!;

    public ApplicationUser User { get; set; } = null!;

    public string TokenHash { get; set; } = null!;

    public Guid FamilyId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public string? RevokedReason { get; set; }
}
