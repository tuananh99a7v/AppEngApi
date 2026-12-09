namespace AppEng.Application.Common.Security;

/// <summary>
/// Request chứa dữ liệu nhạy cảm (mật khẩu, token). Các pipeline behavior sẽ không ghi nội dung request vào log.
/// </summary>
public interface ISensitiveRequest;
