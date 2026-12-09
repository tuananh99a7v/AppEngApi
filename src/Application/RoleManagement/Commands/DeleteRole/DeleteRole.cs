using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.RoleManagement.Commands.DeleteRole;

[Authorize(Permission = Permissions.Roles.Delete)]
public record DeleteRoleCommand(string Id) : IRequest;

public class DeleteRoleCommandHandler(IRoleService roleService) : IRequestHandler<DeleteRoleCommand>
{
    public async ValueTask<Unit> Handle(DeleteRoleCommand request, CancellationToken cancellationToken)
    {
        await roleService.DeleteRoleAsync(request.Id, cancellationToken);

        return Unit.Value;
    }
}
