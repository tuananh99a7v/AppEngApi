using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.RoleManagement.Commands.UpdateRole;

/// <summary>Đổi tên và đặt lại toàn bộ permission của role.</summary>
[Authorize(Permission = AppEng.Domain.Constants.Permissions.Roles.Update)] // tên đầy đủ: record có property cùng tên "Permissions"
public record UpdateRoleCommand(string Id, string Name, IReadOnlyCollection<string> Permissions) : IRequest;

public class UpdateRoleCommandValidator : AbstractValidator<UpdateRoleCommand>
{
    public UpdateRoleCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RoleRules.ApplyTo(RuleFor(x => x.Name));
        RoleRules.ApplyToPermissions(RuleFor(x => x.Permissions));
    }
}

public class UpdateRoleCommandHandler(IRoleService roleService, IPermissionService permissionService, IUser user)
    : IRequestHandler<UpdateRoleCommand>
{
    public async ValueTask<Unit> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
    {
        await PermissionGrantGuard.EnsureCanGrantAsync(permissionService, user.Id!, request.Permissions, cancellationToken);

        await roleService.UpdateRoleAsync(request.Id, request.Name, request.Permissions, cancellationToken);

        return Unit.Value;
    }
}
