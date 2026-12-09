using ValidationException = AppEng.Application.Common.Exceptions.ValidationException;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Models;
using AppEng.Application.Common.Security;
using FluentValidation.Results;

namespace AppEng.Application.Auth.Commands.Register;

/// <summary>Đăng ký tài khoản mới (role mặc định Learner) và đăng nhập luôn. Cần mã mời nếu server có cấu hình.</summary>
public record RegisterCommand(string Email, string Password, string? InviteCode = null) : IRequest<AuthTokens>, ISensitiveRequest;

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.InviteCode).MaximumLength(100);
    }
}

public class RegisterCommandHandler(IAuthService authService, IRegistrationPolicy registrationPolicy) : IRequestHandler<RegisterCommand, AuthTokens>
{
    public async ValueTask<AuthTokens> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var error = registrationPolicy.Check(request.InviteCode) switch
        {
            RegistrationCheck.InvalidInviteCode => "Mã mời không đúng.",
            RegistrationCheck.Closed => "Hiện không mở đăng ký.",
            _ => null,
        };

        if (error is not null)
        {
            throw new ValidationException([new ValidationFailure(nameof(RegisterCommand.InviteCode), error)]);
        }

        return await authService.RegisterAsync(request.Email, request.Password, cancellationToken);
    }
}
