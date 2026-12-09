using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.Auth.Commands.Logout;

/// <summary>Đăng xuất thiết bị hiện tại: thu hồi refresh token (cả chuỗi rotation của nó).</summary>
[Authorize]
public record LogoutCommand(string RefreshToken) : IRequest, ISensitiveRequest;

public class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    public LogoutCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public class LogoutCommandHandler(IAuthService authService, IUser user) : IRequestHandler<LogoutCommand>
{
    public async ValueTask<Unit> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(user.Id!, request.RefreshToken, cancellationToken);

        return Unit.Value;
    }
}
