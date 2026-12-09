using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.Auth.Commands.LogoutAll;

/// <summary>Đăng xuất khỏi mọi thiết bị: thu hồi toàn bộ refresh token của user.</summary>
[Authorize]
public record LogoutAllCommand : IRequest;

public class LogoutAllCommandHandler(IAuthService authService, IUser user) : IRequestHandler<LogoutAllCommand>
{
    public async ValueTask<Unit> Handle(LogoutAllCommand request, CancellationToken cancellationToken)
    {
        await authService.LogoutAllAsync(user.Id!, cancellationToken);

        return Unit.Value;
    }
}
