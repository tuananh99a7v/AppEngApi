using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AppEng.Application.Common.Interfaces;
using AppEng.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AppEng.Infrastructure.Language;

/// <summary>Kết quả tra từ / dịch đã lấy từ dịch vụ ngoài, dùng chung cho mọi user (không chứa dữ liệu cá nhân).</summary>
public class LookupCacheEntry
{
    public string Key { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }
}

/// <summary>
/// Cache bền (PostgreSQL) để giảm số lần gọi dịch vụ ngoài — tiết kiệm hạn mức/chi phí, nhanh hơn, và sống qua lần khởi động lại.
/// Ghi bằng câu lệnh SQL riêng để không đụng tới change tracker của request.
/// </summary>
public class LookupCacheStore(ApplicationDbContext db, TimeProvider time, IOptions<LanguageOptions> options)
{
    public static string KeyFor(string kind, string text)
        => $"{kind}:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}";

    public async Task<Dictionary<string, T?>> GetManyAsync<T>(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var rows = await db.LookupCache.AsNoTracking()
            .Where(e => keys.Contains(e.Key) && e.ExpiresAt > now)
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.Key, r => JsonSerializer.Deserialize<T>(r.Value, ExternalCall.Json));
    }

    public Task SetAsync<T>(string key, T value, CancellationToken cancellationToken, TimeSpan? ttl = null)
    {
        var json = JsonSerializer.Serialize(value, ExternalCall.Json);
        var expires = time.GetUtcNow() + (ttl ?? TimeSpan.FromDays(options.Value.CacheDays));
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "LookupCache" ("Key", "Value", "ExpiresAt") VALUES ({key}, CAST({json} AS jsonb), {expires})
            ON CONFLICT ("Key") DO UPDATE SET "Value" = EXCLUDED."Value", "ExpiresAt" = EXCLUDED."ExpiresAt"
            """, cancellationToken);
    }
}

/// <summary>Decorator: cache kết quả từ điển (kể cả "không tìm thấy", giữ 1 ngày).</summary>
public class CachedDictionaryProvider(IDictionaryProvider inner, LookupCacheStore cache, string providerName) : IDictionaryProvider
{
    public async Task<DictionaryEntry?> LookupAsync(string term, CancellationToken cancellationToken)
    {
        var key = LookupCacheStore.KeyFor($"dict:{providerName}", term.ToLowerInvariant());
        var hit = await cache.GetManyAsync<CachedValue>([key], cancellationToken);
        if (hit.TryGetValue(key, out var cached) && cached is not null) return cached.Entry;

        var entry = await inner.LookupAsync(term, cancellationToken);
        await cache.SetAsync(key, new CachedValue(entry), cancellationToken, entry is null ? TimeSpan.FromDays(1) : null);
        return entry;
    }

    private record CachedValue(DictionaryEntry? Entry);
}

/// <summary>Decorator: cache từng câu đã dịch; chỉ gửi đi các câu chưa có trong cache.</summary>
public class CachedTranslationProvider(ITranslationProvider inner, LookupCacheStore cache, string providerName) : ITranslationProvider
{
    public async Task<IReadOnlyList<string>> TranslateAsync(IReadOnlyList<string> texts, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken)
    {
        string KeyOf(string text) => LookupCacheStore.KeyFor($"tr:{providerName}:{sourceLanguage}-{targetLanguage}", text);

        var keys = texts.Select(KeyOf).ToList();
        var cached = await cache.GetManyAsync<string>(keys.Distinct().ToList(), cancellationToken);

        var missing = texts.Where((_, i) => !cached.ContainsKey(keys[i])).Distinct().ToList();
        if (missing.Count > 0)
        {
            var translated = await inner.TranslateAsync(missing, sourceLanguage, targetLanguage, cancellationToken);
            for (var i = 0; i < missing.Count; i++)
            {
                cached[KeyOf(missing[i])] = translated[i];
                await cache.SetAsync(KeyOf(missing[i]), translated[i], cancellationToken);
            }
        }

        return keys.Select(k => cached[k] ?? string.Empty).ToList();
    }
}
