namespace AppEng.Application.Common.Interfaces;

/// <summary>
/// Tra quyền của user theo dữ liệu trong DB (có cache). Administrator có mọi quyền.
/// </summary>
public interface IPermissionService
{
    Task<bool> IsAdministratorAsync(string userId, CancellationToken cancellationToken = default);

    Task<bool> HasPermissionAsync(string userId, string permission, CancellationToken cancellationToken = default);

    /// <summary>Permission thực tế của user. Administrator: toàn bộ danh mục.</summary>
    Task<IReadOnlyCollection<string>> GetPermissionsAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Gọi sau khi đổi role / permission / gán role để quyền mới có hiệu lực ngay.</summary>
    void InvalidateCache();
}
