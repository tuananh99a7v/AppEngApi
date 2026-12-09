using AppEng.Application.Common.Interfaces;
using AppEng.Domain.Constants;
using AppEng.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;

namespace AppEng.Infrastructure.Identity;

/// <summary>
/// Tín hiệu xoá cache quyền dùng chung cho cả app (singleton).
/// Lưu ý: cache trong RAM — chạy nhiều instance thì cần chuyển sang distributed cache / pub-sub.
/// </summary>
public sealed class PermissionCacheSignal
{
    private CancellationTokenSource _cts = new();

    public IChangeToken GetChangeToken() => new CancellationChangeToken(Volatile.Read(ref _cts).Token);

    public void Invalidate()
    {
        var previous = Interlocked.Exchange(ref _cts, new CancellationTokenSource());
        previous.Cancel();
        previous.Dispose();
    }
}

public sealed class PermissionService(ApplicationDbContext db, IMemoryCache cache, PermissionCacheSignal signal) : IPermissionService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    private sealed record UserAccess(bool IsAdministrator, IReadOnlySet<string> Permissions);

    public async Task<bool> IsAdministratorAsync(string userId, CancellationToken cancellationToken = default)
        => (await GetAccessAsync(userId, cancellationToken)).IsAdministrator;

    public async Task<bool> HasPermissionAsync(string userId, string permission, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);

        return access.IsAdministrator || access.Permissions.Contains(permission);
    }

    public async Task<IReadOnlyCollection<string>> GetPermissionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(userId, cancellationToken);

        return access.IsAdministrator
            ? Permissions.All
            : Permissions.All.Where(access.Permissions.Contains).ToList();
    }

    public void InvalidateCache() => signal.Invalidate();

    private async Task<UserAccess> GetAccessAsync(string userId, CancellationToken cancellationToken)
    {
        var key = $"access:{userId}";

        if (cache.TryGetValue(key, out UserAccess? cached) && cached is not null)
        {
            return cached;
        }

        var changeToken = signal.GetChangeToken();

        var roles = await db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { r.Id, r.Name })
            .ToListAsync(cancellationToken);

        var isAdministrator = roles.Any(r => r.Name == Roles.Administrator);
        var roleIds = roles.Select(r => r.Id).ToList();

        var permissions = isAdministrator
            ? []
            : await db.RoleClaims
                .Where(c => roleIds.Contains(c.RoleId) && c.ClaimType == Permissions.ClaimType && c.ClaimValue != null)
                .Select(c => c.ClaimValue!)
                .Distinct()
                .ToListAsync(cancellationToken);

        var access = new UserAccess(isAdministrator, permissions.ToHashSet());

        using var entry = cache.CreateEntry(key);
        entry.Value = access;
        entry.AbsoluteExpirationRelativeToNow = CacheDuration;
        entry.AddExpirationToken(changeToken);

        return access;
    }
}
