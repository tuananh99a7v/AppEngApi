using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Models;
using AppEng.Application.Common.Security;

namespace AppEng.Application.Auth.Commands.RefreshToken;

public record RefreshTokenCommand(string RefreshToken) : IRequest<AuthTokens>, ISensitiveRequest;

public class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public class RefreshTokenCommandHandler(IAuthService authService) : IRequestHandler<RefreshTokenCommand, AuthTokens>
{
    public async ValueTask<AuthTokens> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
        => await authService.RefreshAsync(request.RefreshToken, cancellationToken);
}
