namespace AppEng.Application.RoleManagement;

/// <param name="IsSystem">Role hệ thống: không xoá / đổi tên được.</param>
/// <param name="IsSuperAdmin">Administrator: có mọi quyền, không sửa được.</param>
public record RoleDto(string Id, string Name, bool IsSystem, bool IsSuperAdmin, IReadOnlyList<string> Permissions);

public record PermissionGroupDto(string Group, IReadOnlyList<string> Permissions);
