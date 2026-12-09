namespace AppEng.Application.Common.Security;

/// <summary>
/// Đánh dấu request cần đăng nhập. Có thể kèm Permission / Roles / Policy.
/// Gắn nhiều attribute có Permission thì user phải có đủ tất cả.
/// Administrator luôn được qua.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public class AuthorizeAttribute : Attribute
{
    public AuthorizeAttribute() { }

    /// <summary>Permission bắt buộc (xem <c>AppEng.Domain.Constants.Permissions</c>). Cách phân quyền nên dùng.</summary>
    public string Permission { get; set; } = string.Empty;

    /// <summary>Danh sách role (phân tách bằng dấu phẩy), có một trong số đó là được. Hạn chế dùng — ưu tiên Permission.</summary>
    public string Roles { get; set; } = string.Empty;

    /// <summary>Tên authorization policy.</summary>
    public string Policy { get; set; } = string.Empty;
}
