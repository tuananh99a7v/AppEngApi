using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.RoleManagement;

namespace AppEng.Application.UserManagement.Commands.SetUserRoles;

/// <summary>Đặt lại toàn bộ role của user.</summary>
[Authorize(Permission = Permissions.Users.ManageRoles)]
public record SetUserRolesCommand(string UserId, IReadOnlyCollection<string> Roles) : IRequest;

public class SetUserRolesCommandValidator : AbstractValidator<SetUserRolesCommand>
{
    public SetUserRolesCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Roles).NotNull();
        RuleForEach(x => x.Roles).NotEmpty();
    }
}

public class SetUserRolesCommandHandler(
    IUserService userService,
    IRoleService roleService,
    IPermissionService permissionService,
    IUser user) : IRequestHandler<SetUserRolesCommand>
{
    public async ValueTask<Unit> Handle(SetUserRolesCommand request, CancellationToken cancellationToken)
    {
        var target = await userService.GetUserAsync(request.UserId, cancellationToken);
        var requested = request.Roles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var added = requested.Where(r => !target.Roles.Contains(r, StringComparer.OrdinalIgnoreCase)).ToList();
        var removed = target.Roles.Where(r => !requested.Contains(r, StringComparer.OrdinalIgnoreCase)).ToList();

        if (!await permissionService.IsAdministratorAsync(user.Id!, cancellationToken))
        {
            // Chỉ Administrator mới được cấp / gỡ role Administrator.
            if (added.Concat(removed).Contains(Roles.Administrator, StringComparer.OrdinalIgnoreCase))
            {
                throw new ForbiddenAccessException();
            }

            // Chỉ được gán role có permission nằm trong quyền của chính mình.
            var roles = await roleService.GetRolesAsync(cancellationToken);
            var grantedPermissions = roles
                .Where(r => added.Contains(r.Name, StringComparer.OrdinalIgnoreCase))
                .SelectMany(r => r.Permissions);

            await PermissionGrantGuard.EnsureCanGrantAsync(permissionService, user.Id!, grantedPermissions, cancellationToken);
        }

        await userService.SetUserRolesAsync(request.UserId, requested, cancellationToken);

        return Unit.Value;
    }
}
