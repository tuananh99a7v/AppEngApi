using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Application.Tags;

namespace AppEng.Application.Words.Commands;

[Authorize(Permission = Permissions.Vocabulary.Update)]
public record UpdateWordCommand(
    Guid Id,
    string Term,
    string Meaning,
    PartOfSpeech PartOfSpeech = PartOfSpeech.Other,
    string? Ipa = null,
    IReadOnlyList<ExampleDto>? Examples = null,
    string? Note = null,
    string? AudioUrl = null,
    IReadOnlyList<string>? Tags = null) : IRequest, IWordInput;

public class UpdateWordCommandValidator : WordInputValidator<UpdateWordCommand>;

public class UpdateWordCommandHandler(IApplicationDbContext db) : IRequestHandler<UpdateWordCommand>
{
    public async ValueTask<Unit> Handle(UpdateWordCommand request, CancellationToken cancellationToken)
    {
        var word = await db.Words.Include(w => w.Tags).FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);
        Guard.Against.NotFound(request.Id, word);

        await DuplicateWordCheck.EnsureUniqueAsync(db, request, word.Id, cancellationToken);

        word.ApplyInput(request);

        word.Tags.Clear();
        foreach (var tag in await TagResolver.ResolveAsync(db, request.Tags, cancellationToken))
        {
            word.Tags.Add(tag);
        }

        await db.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
