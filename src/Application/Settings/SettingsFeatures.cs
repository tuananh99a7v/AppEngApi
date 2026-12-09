using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.Study;
using AppEng.Domain.Scheduling;

namespace AppEng.Application.Settings;

public record SettingsDto(string TimeZone, int DayStartHour, int NewCardsPerDay, int MaxReviewsPerDay, TimeOnly? ReminderTime);

[Authorize]
public record GetSettingsQuery : IRequest<SettingsDto>;

public class GetSettingsQueryHandler(IApplicationDbContext db) : IRequestHandler<GetSettingsQuery, SettingsDto>
{
    public async ValueTask<SettingsDto> Handle(GetSettingsQuery request, CancellationToken cancellationToken)
    {
        var s = await db.GetSettingsAsync(cancellationToken);
        return new SettingsDto(s.TimeZone, s.DayStartHour, s.NewCardsPerDay, s.MaxReviewsPerDay, s.ReminderTime);
    }
}

[Authorize]
public record UpdateSettingsCommand(
    string TimeZone,
    int DayStartHour,
    int NewCardsPerDay,
    int MaxReviewsPerDay,
    TimeOnly? ReminderTime) : IRequest<SettingsDto>;

public class UpdateSettingsCommandValidator : AbstractValidator<UpdateSettingsCommand>
{
    public UpdateSettingsCommandValidator()
    {
        RuleFor(x => x.TimeZone)
            .NotEmpty()
            .Must(StudyCalendar.IsValidTimeZone)
            .WithMessage("Múi giờ '{PropertyValue}' không hợp lệ (dùng tên IANA, ví dụ Asia/Ho_Chi_Minh).");
        RuleFor(x => x.DayStartHour).InclusiveBetween(0, 23);
        RuleFor(x => x.NewCardsPerDay).InclusiveBetween(0, 200);
        RuleFor(x => x.MaxReviewsPerDay).InclusiveBetween(1, 2000);
    }
}

public class UpdateSettingsCommandHandler(IApplicationDbContext db, IUser user) : IRequestHandler<UpdateSettingsCommand, SettingsDto>
{
    public async ValueTask<SettingsDto> Handle(UpdateSettingsCommand request, CancellationToken cancellationToken)
    {
        var settings = await db.UserSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            settings = new UserSettings { UserId = user.Id! };
            db.UserSettings.Add(settings);
        }

        settings.TimeZone = request.TimeZone;
        settings.DayStartHour = request.DayStartHour;
        settings.NewCardsPerDay = request.NewCardsPerDay;
        settings.MaxReviewsPerDay = request.MaxReviewsPerDay;
        settings.ReminderTime = request.ReminderTime;

        await db.SaveChangesAsync(cancellationToken);

        return new SettingsDto(settings.TimeZone, settings.DayStartHour, settings.NewCardsPerDay, settings.MaxReviewsPerDay, settings.ReminderTime);
    }
}
