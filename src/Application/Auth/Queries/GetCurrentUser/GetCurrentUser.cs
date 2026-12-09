using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.UserManagement;

namespace AppEng.Application.Auth.Queries.GetCurrentUser;

/// <summary>Thông tin user đang đăng nhập + permission thực tế (để app ẩn/hiện chức năng).</summary>
[Authorize]
public record GetCurrentUserQuery : IRequest<CurrentUserDto>;

public class GetCurrentUserQueryHandler(IUser user, IUserService userService, IPermissionService permissionService)
    : IRequestHandler<GetCurrentUserQuery, CurrentUserDto>
{
    public async ValueTask<CurrentUserDto> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var userId = user.Id!;
        var profile = await userService.GetUserAsync(userId, cancellationToken);
        var permissions = await permissionService.GetPermissionsAsync(userId, cancellationToken);
        var isAdministrator = await permissionService.IsAdministratorAsync(userId, cancellationToken);

        return new CurrentUserDto(profile.Id, profile.Email, profile.UserName, profile.Roles, permissions, isAdministrator);
    }
}
