using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Models;
using AppEng.Application.Common.Security;

namespace AppEng.Application.Auth.Commands.Register;

/// <summary>Đăng ký tài khoản mới (role mặc định Learner) và đăng nhập luôn.</summary>
public record RegisterCommand(string Email, string Password) : IRequest<AuthTokens>, ISensitiveRequest;

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
    }
}

public class RegisterCommandHandler(IAuthService authService) : IRequestHandler<RegisterCommand, AuthTokens>
{
    public async ValueTask<AuthTokens> Handle(RegisterCommand request, CancellationToken cancellationToken)
        => await authService.RegisterAsync(request.Email, request.Password, cancellationToken);
}
