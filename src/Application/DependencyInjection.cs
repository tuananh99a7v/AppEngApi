using System.Reflection;
using AppEng.Application.Common.Behaviours;
using Microsoft.Extensions.Hosting;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        // Thuật toán lặp lại ngắt quãng (thay bằng FSRS ở đây khi cần).
        builder.Services.AddSingleton<AppEng.Domain.Scheduling.ISchedulingAlgorithm, AppEng.Domain.Scheduling.Sm2Scheduler>();

        // Mediator (martinothamar/Mediator, MIT) — handler được source generator đăng ký lúc build.
        builder.Services.AddMediator(options =>
        {
            // Handler phụ thuộc DbContext (Scoped) nên không dùng Singleton mặc định của Mediator.
            options.ServiceLifetime = ServiceLifetime.Scoped;
            options.Assemblies = [typeof(DependencyInjection).Assembly, typeof(AppEng.Domain.Common.BaseEvent).Assembly];
            // Thứ tự: phần tử đầu là lớp ngoài cùng.
            options.PipelineBehaviors =
            [
                typeof(LoggingBehaviour<,>),
                typeof(UnhandledExceptionBehaviour<,>),
                typeof(AuthorizationBehaviour<,>),
                typeof(ValidationBehaviour<,>),
                typeof(PerformanceBehaviour<,>),
            ];
        });
    }
}
