using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.RoleManagement.Commands.CreateRole;

[Authorize(Permission = AppEng.Domain.Constants.Permissions.Roles.Create)] // tên đầy đủ: record có property cùng tên "Permissions"
public record CreateRoleCommand(string Name, IReadOnlyCollection<string> Permissions) : IRequest<string>;

public class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RoleRules.ApplyTo(RuleFor(x => x.Name));
        RoleRules.ApplyToPermissions(RuleFor(x => x.Permissions));
    }
}

public class CreateRoleCommandHandler(IRoleService roleService, IPermissionService permissionService, IUser user)
    : IRequestHandler<CreateRoleCommand, string>
{
    public async ValueTask<string> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        await PermissionGrantGuard.EnsureCanGrantAsync(permissionService, user.Id!, request.Permissions, cancellationToken);

        return await roleService.CreateRoleAsync(request.Name, request.Permissions, cancellationToken);
    }
}
