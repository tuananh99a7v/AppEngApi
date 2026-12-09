using AppEng.Domain.Entities;

namespace AppEng.Application.Study;

/// <summary>Mức độ nhớ của một từ, hiển thị cho người học.</summary>
public enum LearningStatus
{
    New,
    Learning,
    Review,
    Mature,
}

public static class LearningStatusExtensions
{
    public static LearningStatus ToLearningStatus(CardState state, int intervalDays) => state switch
    {
        CardState.New => LearningStatus.New,
        CardState.Learning or CardState.Relearning => LearningStatus.Learning,
        _ when intervalDays >= ReviewCard.MatureIntervalDays => LearningStatus.Mature,
        _ => LearningStatus.Review,
    };
}
