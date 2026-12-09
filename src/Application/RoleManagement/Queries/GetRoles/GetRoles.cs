using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.RoleManagement.Queries.GetRoles;

[Authorize(Permission = Permissions.Roles.View)]
public record GetRolesQuery : IRequest<IReadOnlyList<RoleDto>>;

public class GetRolesQueryHandler(IRoleService roleService) : IRequestHandler<GetRolesQuery, IReadOnlyList<RoleDto>>
{
    public async ValueTask<IReadOnlyList<RoleDto>> Handle(GetRolesQuery request, CancellationToken cancellationToken)
        => await roleService.GetRolesAsync(cancellationToken);
}
