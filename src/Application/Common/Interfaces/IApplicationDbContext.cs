using AppEng.Domain.Entities;

namespace AppEng.Application.Common.Interfaces;

/// <summary>
/// Các DbSet đã được lọc sẵn theo user đang đăng nhập (global query filter) —
/// handler không cần tự thêm điều kiện UserId.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Word> Words { get; }

    DbSet<Tag> Tags { get; }

    DbSet<ReviewCard> ReviewCards { get; }

    DbSet<ReviewLog> ReviewLogs { get; }

    DbSet<UserSettings> UserSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
