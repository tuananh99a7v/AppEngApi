using System.Threading.RateLimiting;

namespace AppEng.Web.Infrastructure;

/// <summary>
/// Giới hạn số lần gọi các API dùng dịch vụ ngoài (tra từ, dịch, ngữ pháp, bài tập) theo từng user,
/// để một người không làm cạn hạn mức chung. Vượt giới hạn → 429.
/// </summary>
public static class LanguageRateLimit
{
    public const string Policy = "language";

    public static void AddLanguageRateLimit(this IServiceCollection services, IConfiguration configuration)
    {
        var permitPerMinute = configuration.GetValue("Language:RequestsPerMinute", 30);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Policy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permitPerMinute, Window = TimeSpan.FromMinutes(1) }));
        });
    }
}
