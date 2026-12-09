using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.Tags;

namespace AppEng.Application.Words.Commands;

[Authorize(Permission = Permissions.Vocabulary.Create)]
public record CreateWordCommand(
    string Term,
    string Meaning,
    PartOfSpeech PartOfSpeech = PartOfSpeech.Other,
    string? Ipa = null,
    IReadOnlyList<ExampleDto>? Examples = null,
    string? Note = null,
    string? AudioUrl = null,
    IReadOnlyList<string>? Tags = null,
    WordSource Source = WordSource.Manual) : IRequest<Guid>, IWordInput;

public class CreateWordCommandValidator : WordInputValidator<CreateWordCommand>
{
    public CreateWordCommandValidator() => RuleFor(x => x.Source).IsInEnum();
}

public class CreateWordCommandHandler(IApplicationDbContext db, TimeProvider time) : IRequestHandler<CreateWordCommand, Guid>
{
    public async ValueTask<Guid> Handle(CreateWordCommand request, CancellationToken cancellationToken)
    {
        await DuplicateWordCheck.EnsureUniqueAsync(db, request, null, cancellationToken);

        var word = new Word { Source = request.Source };
        word.ApplyInput(request);

        foreach (var tag in await TagResolver.ResolveAsync(db, request.Tags, cancellationToken))
        {
            word.Tags.Add(tag);
        }

        // Mỗi từ có một thẻ học (Anh → Việt), bắt đầu ở trạng thái New.
        word.Cards.Add(ReviewCard.CreateNew(time.GetUtcNow()));

        db.Words.Add(word);
        await db.SaveChangesAsync(cancellationToken);

        return word.Id;
    }
}
