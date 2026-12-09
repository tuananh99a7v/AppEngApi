namespace AppEng.Application.Common.Interfaces;

public enum RegistrationCheck
{
    Allowed,
    InvalidInviteCode,
    Closed,
}

/// <summary>Ai được tự đăng ký tài khoản (mã mời / đóng / mở).</summary>
public interface IRegistrationPolicy
{
    RegistrationCheck Check(string? inviteCode);
}
