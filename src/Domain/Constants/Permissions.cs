using System.Reflection;

namespace AppEng.Domain.Constants;

/// <summary>
/// Danh mục permission — nguồn sự thật duy nhất. Code chỉ kiểm tra permission, không kiểm tra tên role.
/// Quy ước: "{Module}.{Action}". Thêm hằng số mới ở đây là đủ: lúc khởi động hệ thống tự đồng bộ,
/// permission bị xoá khỏi danh mục sẽ tự bị gỡ khỏi các role.
/// </summary>
public static class Permissions
{
    /// <summary>Claim type dùng để lưu permission của role (bảng AspNetRoleClaims).</summary>
    public const string ClaimType = "permission";

    public static class Users
    {
        public const string View = "Users.View";
        public const string ManageRoles = "Users.ManageRoles";
    }

    public static class Roles
    {
        public const string View = "Roles.View";
        public const string Create = "Roles.Create";
        public const string Update = "Roles.Update";
        public const string Delete = "Roles.Delete";
    }

    public static class Vocabulary
    {
        public const string View = "Vocabulary.View";
        public const string Create = "Vocabulary.Create";
        public const string Update = "Vocabulary.Update";
        public const string Delete = "Vocabulary.Delete";
    }

    public static class Lessons
    {
        public const string View = "Lessons.View";
        public const string Create = "Lessons.Create";
        public const string Update = "Lessons.Update";
        public const string Delete = "Lessons.Delete";
    }

    private static readonly Lazy<IReadOnlyList<string>> _all = new(() => typeof(Permissions)
        .GetNestedTypes(BindingFlags.Public | BindingFlags.Static)
        .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
        .Where(f => f is { IsLiteral: true, IsInitOnly: false } && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToList());

    private static readonly Lazy<IReadOnlySet<string>> _set = new(() => new HashSet<string>(_all.Value));

    /// <summary>Toàn bộ permission, theo thứ tự khai báo.</summary>
    public static IReadOnlyList<string> All => _all.Value;

    public static bool Exists(string permission) => _set.Value.Contains(permission);

    /// <summary>Tên module của permission, ví dụ "Vocabulary" từ "Vocabulary.Create".</summary>
    public static string GroupOf(string permission) => permission.Split('.')[0];
}
