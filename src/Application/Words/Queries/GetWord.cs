using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.Study;

namespace AppEng.Application.Words.Queries;

[Authorize(Permission = Permissions.Vocabulary.View)]
public record GetWordQuery(Guid Id) : IRequest<WordDto>;

public class GetWordQueryHandler(IApplicationDbContext db) : IRequestHandler<GetWordQuery, WordDto>
{
    public async ValueTask<WordDto> Handle(GetWordQuery request, CancellationToken cancellationToken)
    {
        var word = await db.Words
            .AsNoTracking()
            .Include(w => w.Tags)
            .Include(w => w.Cards)
            .FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);
        Guard.Against.NotFound(request.Id, word);

        return word.ToDto();
    }
}

internal static class WordDtoMapping
{
    public static WordDto ToDto(this Word word)
    {
        var card = word.Cards.FirstOrDefault();

        return new WordDto(
            word.Id,
            word.Term,
            word.Ipa,
            word.PartOfSpeech,
            word.Meaning,
            word.Examples.Select(e => new ExampleDto(e.Text, e.Translation)).ToList(),
            word.Note,
            word.AudioUrl,
            word.Tags.Select(t => t.Name).Order().ToList(),
            card is null ? LearningStatus.New : LearningStatusExtensions.ToLearningStatus(card.State, card.IntervalDays),
            card?.Due,
            card?.IntervalDays ?? 0,
            card?.Lapses ?? 0,
            word.Created,
            word.LastModified);
    }
}
