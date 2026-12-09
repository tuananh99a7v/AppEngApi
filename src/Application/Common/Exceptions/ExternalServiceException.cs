namespace AppEng.Application.Common.Exceptions;

/// <summary>
/// Dịch vụ bên ngoài (từ điển, dịch, ngữ pháp) lỗi, hết hạn mức hoặc chưa được cấu hình (HTTP 503).
/// </summary>
public class ExternalServiceException(string service, string message, Exception? inner = null, bool notConfigured = false)
    : Exception(message, inner)
{
    /// <summary>"dictionary", "translation" hoặc "grammar".</summary>
    public string Service { get; } = service;

    public bool NotConfigured { get; } = notConfigured;
}
