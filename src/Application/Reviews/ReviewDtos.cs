using AppEng.Application.Study;
using AppEng.Application.Words;

namespace AppEng.Application.Reviews;

/// <summary>Khoảng cách đến lần ôn sau (phút) nếu chọn từng mức — app hiển thị trên nút.</summary>
public record NextIntervalsDto(int Again, int Hard, int Good, int Easy);

public record ReviewCardDto(
    Guid CardId,
    Guid WordId,
    LearningStatus Status,
    string Term,
    string? Ipa,
    PartOfSpeech PartOfSpeech,
    string Meaning,
    IReadOnlyList<ExampleDto> Examples,
    string? Note,
    string? AudioUrl,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string>? Choices,
    NextIntervalsDto NextIntervals);

public record ReviewQueueDto(DateOnly StudyDate, ReviewCountsDto Counts, IReadOnlyList<ReviewCardDto> Cards);

public record ReviewResultDto(
    Guid CardId,
    LearningStatus Status,
    DateTimeOffset Due,
    int IntervalDays,
    double EaseFactor,
    ReviewCountsDto Counts);
