using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.Study;
using AppEng.Domain.Scheduling;

namespace AppEng.Application.Reviews;

/// <summary>
/// Ghi nhận một lượt ôn: tính lịch mới bằng SM-2, cập nhật thẻ và thêm log trong cùng một transaction.
/// Gửi lại cùng <see cref="ClientReviewId"/> trả về kết quả cũ, không chấm hai lần (an toàn khi app retry).
/// </summary>
[Authorize(Permission = Permissions.Vocabulary.View)]
public record SubmitReviewCommand(
    Guid ClientReviewId,
    Guid CardId,
    ReviewRating Rating,
    ReviewMode Mode = ReviewMode.Flashcard,
    int DurationMs = 0,
    string? Answer = null) : IRequest<ReviewResultDto>;

public class SubmitReviewCommandValidator : AbstractValidator<SubmitReviewCommand>
{
    public SubmitReviewCommandValidator()
    {
        RuleFor(x => x.ClientReviewId).NotEmpty();
        RuleFor(x => x.CardId).NotEmpty();
        RuleFor(x => x.Rating).IsInEnum();
        RuleFor(x => x.Mode).IsInEnum();
        RuleFor(x => x.DurationMs).InclusiveBetween(0, 3_600_000);
        RuleFor(x => x.Answer).MaximumLength(200);
    }
}

public class SubmitReviewCommandHandler(IApplicationDbContext db, TimeProvider time, ISchedulingAlgorithm scheduler)
    : IRequestHandler<SubmitReviewCommand, ReviewResultDto>
{
    public async ValueTask<ReviewResultDto> Handle(SubmitReviewCommand request, CancellationToken cancellationToken)
    {
        var study = await db.GetStudyContextAsync(time, cancellationToken);

        var previous = await FindPreviousAsync(request, cancellationToken);
        if (previous is not null)
        {
            return await ToResultAsync(previous, study, cancellationToken);
        }

        var card = await db.ReviewCards.FirstOrDefaultAsync(c => c.Id == request.CardId, cancellationToken);
        Guard.Against.NotFound(request.CardId, card);

        var before = card.ToSchedule();
        var after = scheduler.Next(before, request.Rating, study.Now, study.Calendar, FuzzSeed.For(card));
        card.Apply(after, study.Now);

        var log = new ReviewLog
        {
            ClientReviewId = request.ClientReviewId,
            CardId = card.Id,
            ReviewedAt = study.Now,
            StudyDate = study.Today,
            Rating = request.Rating,
            Mode = request.Mode,
            DurationMs = request.DurationMs,
            Answer = string.IsNullOrWhiteSpace(request.Answer) ? null : request.Answer.Trim(),
            StateBefore = before.State,
            IntervalBefore = before.IntervalDays,
            EaseBefore = before.EaseFactor,
            StateAfter = after.State,
            IntervalAfter = after.IntervalDays,
            EaseAfter = after.EaseFactor,
            DueAfter = after.Due,
        };
        db.ReviewLogs.Add(log);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Hai request cùng ClientReviewId chạy song song: bản kia đã lưu trước.
            previous = await FindPreviousAsync(request, cancellationToken);
            if (previous is null) throw;
            return await ToResultAsync(previous, study, cancellationToken);
        }

        return await ToResultAsync(log, study, cancellationToken);
    }

    private async Task<ReviewLog?> FindPreviousAsync(SubmitReviewCommand request, CancellationToken cancellationToken)
    {
        var previous = await db.ReviewLogs.AsNoTracking()
            .FirstOrDefaultAsync(l => l.ClientReviewId == request.ClientReviewId, cancellationToken);

        if (previous is not null && previous.CardId != request.CardId)
        {
            throw new ConflictException("ClientReviewId đã được dùng cho một thẻ khác.");
        }

        return previous;
    }

    private async Task<ReviewResultDto> ToResultAsync(ReviewLog log, StudyContext study, CancellationToken cancellationToken)
        => new(
            log.CardId,
            LearningStatusExtensions.ToLearningStatus(log.StateAfter, log.IntervalAfter),
            log.DueAfter,
            log.IntervalAfter,
            log.EaseAfter,
            await db.GetReviewCountsAsync(study, cancellationToken));
}
