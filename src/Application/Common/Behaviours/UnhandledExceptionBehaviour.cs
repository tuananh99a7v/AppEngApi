using AppEng.Application.Common.Security;
using Microsoft.Extensions.Logging;

namespace AppEng.Application.Common.Behaviours;

public class UnhandledExceptionBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IMessage
{
    private readonly ILogger<TRequest> _logger;

    public UnhandledExceptionBehaviour(ILogger<TRequest> logger)
    {
        _logger = logger;
    }

    public async ValueTask<TResponse> Handle(TRequest request, MessageHandlerDelegate<TRequest, TResponse> next, CancellationToken cancellationToken)
    {
        try
        {
            return await next(request, cancellationToken);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Lỗi nghiệp vụ dự kiến (dữ liệu sai, không tìm thấy, trùng, không có quyền) → 4xx, không phải sự cố.
            _logger.LogInformation("AppEng Request: {Name} rejected with {Exception}: {Message}", typeof(TRequest).Name, ex.GetType().Name, ex.Message);

            throw;
        }
        catch (Exceptions.ExternalServiceException ex)
        {
            // Dịch vụ ngoài lỗi / hết hạn mức / chưa cấu hình → 503. Sự cố vận hành, không phải bug: Warning, không kèm stack trace.
            _logger.LogWarning("AppEng Request: {Name} failed, external service {Service} unavailable: {Message} ({Inner})",
                typeof(TRequest).Name, ex.Service, ex.Message, ex.InnerException?.Message);

            throw;
        }
        catch (Exception ex)
        {
            var requestName = typeof(TRequest).Name;

            _logger.LogError(ex, "AppEng Request: Unhandled Exception for Request {Name} {@Request}", requestName, request is ISensitiveRequest ? "[redacted]" : (object)request);

            throw;
        }
    }

    private static bool IsExpected(Exception ex) => ex is
        Exceptions.ValidationException or
        Exceptions.ForbiddenAccessException or
        Exceptions.ConflictException or
        NotFoundException or
        UnauthorizedAccessException;
}
