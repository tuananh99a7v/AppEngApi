using AppEng.Application.Common.Interfaces;
using AppEng.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AppEng.Infrastructure.Data.Interceptors;

/// <summary>
/// Gán UserId của user đang đăng nhập cho dữ liệu riêng (<see cref="IUserOwned"/>) khi thêm mới,
/// và chặn sửa dữ liệu của người khác.
/// </summary>
public class UserOwnedEntityInterceptor(IUser user) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext? context)
    {
        if (context is null) return;

        foreach (var entry in context.ChangeTracker.Entries<IUserOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

            var userId = user.Id ?? throw new InvalidOperationException("Cannot save user-owned data without an authenticated user.");

            if (entry.State == EntityState.Added && string.IsNullOrEmpty(entry.Entity.UserId))
            {
                entry.Entity.UserId = userId;
            }
            else if (entry.Entity.UserId != userId)
            {
                throw new InvalidOperationException($"{entry.Metadata.ClrType.Name} does not belong to the current user.");
            }
        }
    }
}
