using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Models;
using AppEng.Application.Common.Security;
using AppEng.Application.Study;

namespace AppEng.Application.Words.Queries;

public enum WordSort
{
    Newest,
    Oldest,
    Term,
    Due,
}

/// <summary>Danh sách từ có tìm kiếm (không cần gõ dấu), lọc theo tag / ngày thêm / mức độ nhớ, phân trang.</summary>
[Authorize(Permission = Permissions.Vocabulary.View)]
public record GetWordsQuery(
    string? Search = null,
    string? Tag = null,
    DateOnly? From = null,
    DateOnly? To = null,
    LearningStatus? Status = null,
    WordSort Sort = WordSort.Newest,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<WordListItemDto>>;

public class GetWordsQueryValidator : AbstractValidator<GetWordsQuery>
{
    public GetWordsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From.HasValue && x.To.HasValue);
    }
}

public class GetWordsQueryHandler(IApplicationDbContext db, TimeProvider time)
    : IRequestHandler<GetWordsQuery, PagedResult<WordListItemDto>>
{
    public async ValueTask<PagedResult<WordListItemDto>> Handle(GetWordsQuery request, CancellationToken cancellationToken)
    {
        var query = db.Words.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = $"%{EscapeLike(TextNormalizer.Search(request.Search))}%";
            query = query.Where(w => EF.Functions.Like(w.SearchText, pattern, "\\"));
        }

        if (!string.IsNullOrWhiteSpace(request.Tag))
        {
            var tagKey = TextNormalizer.Key(request.Tag);
            query = query.Where(w => w.Tags.Any(t => t.NameNormalized == tagKey));
        }

        if (request.From.HasValue || request.To.HasValue)
        {
            var calendar = (await db.GetStudyContextAsync(time, cancellationToken)).Calendar;
            if (request.From is { } from)
            {
                var start = calendar.StartOf(from);
                query = query.Where(w => w.Created >= start);
            }
            if (request.To is { } to)
            {
                var end = calendar.StartOf(to.AddDays(1));
                query = query.Where(w => w.Created < end);
            }
        }

        query = request.Status switch
        {
            LearningStatus.New => query.Where(w => w.Cards.Any(c => c.State == CardState.New)),
            LearningStatus.Learning => query.Where(w => w.Cards.Any(c => c.State == CardState.Learning || c.State == CardState.Relearning)),
            LearningStatus.Review => query.Where(w => w.Cards.Any(c => c.State == CardState.Review && c.IntervalDays < ReviewCard.MatureIntervalDays)),
            LearningStatus.Mature => query.Where(w => w.Cards.Any(c => c.State == CardState.Review && c.IntervalDays >= ReviewCard.MatureIntervalDays)),
            _ => query,
        };

        query = request.Sort switch
        {
            WordSort.Oldest => query.OrderBy(w => w.Created),
            WordSort.Term => query.OrderBy(w => w.TermNormalized).ThenBy(w => w.PartOfSpeech),
            WordSort.Due => query.OrderBy(w => w.Cards.Min(c => c.Due)),
            _ => query.OrderByDescending(w => w.Created),
        };

        var total = await query.CountAsync(cancellationToken);

        var rows = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(w => new
            {
                w.Id,
                w.Term,
                w.Ipa,
                w.PartOfSpeech,
                w.Meaning,
                Tags = w.Tags.OrderBy(t => t.Name).Select(t => t.Name).ToList(),
                w.Created,
                Card = w.Cards.Select(c => new { c.State, c.IntervalDays, c.Due }).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new WordListItemDto(
                r.Id,
                r.Term,
                r.Ipa,
                r.PartOfSpeech,
                r.Meaning,
                r.Tags,
                r.Card is null ? LearningStatus.New : LearningStatusExtensions.ToLearningStatus(r.Card.State, r.Card.IntervalDays),
                r.Card?.Due,
                r.Created))
            .ToList();

        return new PagedResult<WordListItemDto>(items, request.Page, request.PageSize, total);
    }

    private static string EscapeLike(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
