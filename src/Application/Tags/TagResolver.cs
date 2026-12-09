using AppEng.Application.Common.Interfaces;

namespace AppEng.Application.Tags;

internal static class TagResolver
{
    /// <summary>Tìm tag theo tên (không phân biệt hoa thường); tag chưa có thì tạo mới.</summary>
    public static async Task<List<Tag>> ResolveAsync(IApplicationDbContext db, IEnumerable<string>? names, CancellationToken cancellationToken)
    {
        var wanted = (names ?? [])
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .GroupBy(TextNormalizer.Key)
            .ToDictionary(g => g.Key, g => g.First().Trim());

        if (wanted.Count == 0) return [];

        var keys = wanted.Keys.ToList();
        var existing = await db.Tags.Where(t => keys.Contains(t.NameNormalized)).ToListAsync(cancellationToken);

        foreach (var (key, name) in wanted)
        {
            if (existing.Any(t => t.NameNormalized == key)) continue;

            var tag = new Tag();
            tag.SetName(name);
            db.Tags.Add(tag);
            existing.Add(tag);
        }

        return existing;
    }
}
