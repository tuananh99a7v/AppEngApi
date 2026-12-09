using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.Words.Commands;

/// <summary>Xoá từ kèm thẻ học và lịch sử ôn của nó.</summary>
[Authorize(Permission = Permissions.Vocabulary.Delete)]
public record DeleteWordCommand(Guid Id) : IRequest;

public class DeleteWordCommandHandler(IApplicationDbContext db) : IRequestHandler<DeleteWordCommand>
{
    public async ValueTask<Unit> Handle(DeleteWordCommand request, CancellationToken cancellationToken)
    {
        var word = await db.Words.FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);
        Guard.Against.NotFound(request.Id, word);

        db.Words.Remove(word);
        await db.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}

/// <summary>Học lại từ đầu: đưa thẻ về trạng thái New (giữ lịch sử ôn).</summary>
[Authorize(Permission = Permissions.Vocabulary.Update)]
public record ResetWordProgressCommand(Guid Id) : IRequest;

public class ResetWordProgressCommandHandler(IApplicationDbContext db, TimeProvider time) : IRequestHandler<ResetWordProgressCommand>
{
    public async ValueTask<Unit> Handle(ResetWordProgressCommand request, CancellationToken cancellationToken)
    {
        var cards = await db.ReviewCards.Where(c => c.WordId == request.Id).ToListAsync(cancellationToken);
        if (cards.Count == 0)
        {
            throw new NotFoundException(request.Id.ToString(), nameof(Word));
        }

        var now = time.GetUtcNow();
        cards.ForEach(c => c.Reset(now));
        await db.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
