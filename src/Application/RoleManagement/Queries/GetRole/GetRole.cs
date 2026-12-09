using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.RoleManagement.Queries.GetRole;

[Authorize(Permission = Permissions.Roles.View)]
public record GetRoleQuery(string Id) : IRequest<RoleDto>;

public class GetRoleQueryHandler(IRoleService roleService) : IRequestHandler<GetRoleQuery, RoleDto>
{
    public async ValueTask<RoleDto> Handle(GetRoleQuery request, CancellationToken cancellationToken)
        => await roleService.GetRoleAsync(request.Id, cancellationToken);
}
