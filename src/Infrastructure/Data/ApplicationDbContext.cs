using System.Reflection;
using AppEng.Application.Common.Interfaces;
using AppEng.Domain.Common;
using AppEng.Domain.Entities;
using AppEng.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AppEng.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>, IApplicationDbContext
{
    private readonly IUser? _user;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IUser? user = null) : base(options)
    {
        _user = user;
    }

    /// <summary>User đang đăng nhập; null (không có request) thì mọi dữ liệu từ vựng bị ẩn.</summary>
    private string? CurrentUserId => _user?.Id;

    public DbSet<Word> Words => Set<Word>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<ReviewCard> ReviewCards => Set<ReviewCard>();

    public DbSet<ReviewLog> ReviewLogs => Set<ReviewLog>();

    public DbSet<UserSettings> UserSettings => Set<UserSettings>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Language.LookupCacheEntry> LookupCache => Set<Language.LookupCacheEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasPostgresExtension("pg_trgm");
        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // Dữ liệu riêng từng user: mọi truy vấn tự lọc theo user đang đăng nhập.
        builder.Entity<Word>().HasQueryFilter(e => e.UserId == CurrentUserId);
        builder.Entity<Tag>().HasQueryFilter(e => e.UserId == CurrentUserId);
        builder.Entity<WordTag>().HasQueryFilter(e => e.Word.UserId == CurrentUserId);
        builder.Entity<ReviewCard>().HasQueryFilter(e => e.UserId == CurrentUserId);
        builder.Entity<ReviewLog>().HasQueryFilter(e => e.UserId == CurrentUserId);
        builder.Entity<UserSettings>().HasQueryFilter(e => e.UserId == CurrentUserId);
    }
}
