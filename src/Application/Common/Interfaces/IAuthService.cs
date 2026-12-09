using AppEng.Application.Common.Models;

namespace AppEng.Application.Common.Interfaces;

/// <summary>
/// Đăng nhập / đăng ký / refresh / logout. Sai thông tin hoặc token không hợp lệ → <see cref="UnauthorizedAccessException"/>.
/// </summary>
public interface IAuthService
{
    Task<AuthTokens> RegisterAsync(string email, string password, CancellationToken cancellationToken);

    Task<AuthTokens> LoginAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>Đổi refresh token lấy cặp token mới (rotation). Dùng lại token cũ → thu hồi cả phiên.</summary>
    Task<AuthTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>Đăng xuất phiên (thiết bị) ứng với refresh token.</summary>
    Task LogoutAsync(string userId, string refreshToken, CancellationToken cancellationToken);

    /// <summary>Đăng xuất khỏi mọi thiết bị.</summary>
    Task LogoutAllAsync(string userId, CancellationToken cancellationToken);
}
