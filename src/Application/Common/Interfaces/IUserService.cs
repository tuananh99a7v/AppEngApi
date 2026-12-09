using AppEng.Application.UserManagement;

namespace AppEng.Application.Common.Interfaces;

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken cancellationToken);

    /// <exception cref="Ardalis.GuardClauses.NotFoundException">Không có user.</exception>
    Task<UserDto> GetUserAsync(string id, CancellationToken cancellationToken);

    /// <summary>Đặt lại toàn bộ role của user. Không cho gỡ Administrator cuối cùng.</summary>
    Task SetUserRolesAsync(string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken);
}
