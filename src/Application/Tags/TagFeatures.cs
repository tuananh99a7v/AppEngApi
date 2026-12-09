using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;

namespace AppEng.Application.Tags;

public record TagDto(Guid Id, string Name, string? Color, int WordCount);

[Authorize(Permission = Permissions.Vocabulary.View)]
public record GetTagsQuery : IRequest<IReadOnlyList<TagDto>>;

public class GetTagsQueryHandler(IApplicationDbContext db) : IRequestHandler<GetTagsQuery, IReadOnlyList<TagDto>>
{
    public async ValueTask<IReadOnlyList<TagDto>> Handle(GetTagsQuery request, CancellationToken cancellationToken)
        => await db.Tags
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TagDto(t.Id, t.Name, t.Color, t.Words.Count))
            .ToListAsync(cancellationToken);
}

public abstract class TagInputValidator<T> : AbstractValidator<T>
{
    protected void ApplyRules(Func<T, string> name, Func<T, string?> color)
    {
        RuleFor(x => name(x)).NotEmpty().MaximumLength(Tag.NameMaxLength).OverridePropertyName("Name");
        RuleFor(x => color(x))
            .Matches("^#[0-9A-Fa-f]{6}$").When(x => !string.IsNullOrEmpty(color(x)))
            .OverridePropertyName("Color")
            .WithMessage("'Color' phải có dạng #RRGGBB.");
    }
}

[Authorize(Permission = Permissions.Vocabulary.Create)]
public record CreateTagCommand(string Name, string? Color = null) : IRequest<Guid>;

public class CreateTagCommandValidator : TagInputValidator<CreateTagCommand>
{
    public CreateTagCommandValidator() => ApplyRules(x => x.Name, x => x.Color);
}

public class CreateTagCommandHandler(IApplicationDbContext db) : IRequestHandler<CreateTagCommand, Guid>
{
    public async ValueTask<Guid> Handle(CreateTagCommand request, CancellationToken cancellationToken)
    {
        await EnsureUniqueAsync(db, request.Name, null, cancellationToken);

        var tag = new Tag { Color = request.Color };
        tag.SetName(request.Name);
        db.Tags.Add(tag);
        await db.SaveChangesAsync(cancellationToken);

        return tag.Id;
    }

    internal static async Task EnsureUniqueAsync(IApplicationDbContext db, string name, Guid? excludeId, CancellationToken cancellationToken)
    {
        var key = TextNormalizer.Key(name);
        if (await db.Tags.AnyAsync(t => t.NameNormalized == key && t.Id != excludeId, cancellationToken))
        {
            throw new ConflictException($"Tag '{name.Trim()}' đã tồn tại.");
        }
    }
}

[Authorize(Permission = Permissions.Vocabulary.Update)]
public record UpdateTagCommand(Guid Id, string Name, string? Color = null) : IRequest;

public class UpdateTagCommandValidator : TagInputValidator<UpdateTagCommand>
{
    public UpdateTagCommandValidator() => ApplyRules(x => x.Name, x => x.Color);
}

public class UpdateTagCommandHandler(IApplicationDbContext db) : IRequestHandler<UpdateTagCommand>
{
    public async ValueTask<Unit> Handle(UpdateTagCommand request, CancellationToken cancellationToken)
    {
        var tag = await db.Tags.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        Guard.Against.NotFound(request.Id, tag);

        await CreateTagCommandHandler.EnsureUniqueAsync(db, request.Name, tag.Id, cancellationToken);

        tag.SetName(request.Name);
        tag.Color = request.Color;
        await db.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}

/// <summary>Xoá tag (các từ vẫn giữ nguyên, chỉ bỏ gắn tag).</summary>
[Authorize(Permission = Permissions.Vocabulary.Delete)]
public record DeleteTagCommand(Guid Id) : IRequest;

public class DeleteTagCommandHandler(IApplicationDbContext db) : IRequestHandler<DeleteTagCommand>
{
    public async ValueTask<Unit> Handle(DeleteTagCommand request, CancellationToken cancellationToken)
    {
        var tag = await db.Tags.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);
        Guard.Against.NotFound(request.Id, tag);

        db.Tags.Remove(tag);
        await db.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
