using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Models;
using AppEng.Application.Common.Security;

namespace AppEng.Application.Auth.Commands.Login;

public record LoginCommand(string Email, string Password) : IRequest<AuthTokens>, ISensitiveRequest;

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class LoginCommandHandler(IAuthService authService) : IRequestHandler<LoginCommand, AuthTokens>
{
    public async ValueTask<AuthTokens> Handle(LoginCommand request, CancellationToken cancellationToken)
        => await authService.LoginAsync(request.Email, request.Password, cancellationToken);
}
