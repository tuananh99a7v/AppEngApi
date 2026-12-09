using System.Security.Cryptography;
using System.Text;
using AppEng.Application.Common.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AppEng.Infrastructure.Identity;

public sealed class RegistrationOptions
{
    public const string SectionName = "Registration";

    /// <summary>
    /// Mã mời. Có giá trị ⇒ đăng ký phải nhập đúng mã. Để trống ⇒ chỉ môi trường Development
    /// được đăng ký tự do, còn lại đóng đăng ký.
    /// </summary>
    public string? InviteCode { get; set; }
}

public sealed class RegistrationPolicy(IOptions<RegistrationOptions> options, IHostEnvironment environment) : IRegistrationPolicy
{
    public RegistrationCheck Check(string? inviteCode)
    {
        var expected = options.Value.InviteCode;

        if (string.IsNullOrWhiteSpace(expected))
        {
            return environment.IsDevelopment() ? RegistrationCheck.Allowed : RegistrationCheck.Closed;
        }

        var matches = inviteCode is not null && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(inviteCode.Trim()),
            Encoding.UTF8.GetBytes(expected.Trim()));

        return matches ? RegistrationCheck.Allowed : RegistrationCheck.InvalidInviteCode;
    }
}
