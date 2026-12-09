using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.UserManagement.Queries.GetUsers;

[Authorize(Permission = Permissions.Users.View)]
public record GetUsersQuery : IRequest<IReadOnlyList<UserDto>>;

public class GetUsersQueryHandler(IUserService userService) : IRequestHandler<GetUsersQuery, IReadOnlyList<UserDto>>
{
    public async ValueTask<IReadOnlyList<UserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
        => await userService.GetUsersAsync(cancellationToken);
}
