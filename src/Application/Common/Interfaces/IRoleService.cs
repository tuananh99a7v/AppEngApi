using AppEng.Application.RoleManagement;

namespace AppEng.Application.Common.Interfaces;

public interface IRoleService
{
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken);

    /// <exception cref="Ardalis.GuardClauses.NotFoundException">Không có role.</exception>
    Task<RoleDto> GetRoleAsync(string id, CancellationToken cancellationToken);

    Task<string> CreateRoleAsync(string name, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken);

    Task UpdateRoleAsync(string id, string name, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken);

    Task DeleteRoleAsync(string id, CancellationToken cancellationToken);
}
