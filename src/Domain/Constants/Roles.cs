namespace AppEng.Domain.Constants;

public static class Roles
{
    /// <summary>
    /// Super admin: vượt qua mọi kiểm tra role / policy / permission.
    /// Role hệ thống — không sửa, xoá hay đổi tên được, và luôn phải còn ít nhất một user giữ role này.
    /// </summary>
    public const string Administrator = nameof(Administrator);

    /// <summary>Soạn nội dung học (từ vựng, bài học).</summary>
    public const string ContentEditor = nameof(ContentEditor);

    /// <summary>Người học — role mặc định khi đăng ký. Role hệ thống: sửa được permission, không xoá/đổi tên.</summary>
    public const string Learner = nameof(Learner);

    /// <summary>Các role không xoá / đổi tên được.</summary>
    public static readonly IReadOnlySet<string> System = new HashSet<string> { Administrator, Learner };
}
