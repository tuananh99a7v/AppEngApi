using AppEng.Application.Common.Interfaces;
using AppEng.Application.UserManagement;
using AppEng.Domain.Constants;
using AppEng.Infrastructure.Data;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ValidationException = AppEng.Application.Common.Exceptions.ValidationException;

namespace AppEng.Infrastructure.Identity;

public sealed class UserService(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    ApplicationDbContext db,
    IPermissionService permissionService,
    TimeProvider timeProvider) : IUserService
{
    public async Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        var users = await db.Users.AsNoTracking()
            .OrderBy(u => u.Email)
            .Select(u => new { u.Id, u.Email, u.UserName, u.LockoutEnd })
            .ToListAsync(cancellationToken);

        var userRoles = await db.UserRoles.AsNoTracking()
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .ToListAsync(cancellationToken);

        var rolesByUser = userRoles.ToLookup(x => x.UserId, x => x.Name!);

        return users
            .Select(u => new UserDto(u.Id, u.Email, u.UserName, rolesByUser[u.Id].Order().ToList(), u.LockoutEnd > now))
            .ToList();
    }

    public async Task<UserDto> GetUserAsync(string id, CancellationToken cancellationToken)
    {
        var user = await FindAsync(id);
        var roles = await userManager.GetRolesAsync(user);

        return new UserDto(user.Id, user.Email, user.UserName, roles.Order().ToList(), await userManager.IsLockedOutAsync(user));
    }

    public async Task SetUserRolesAsync(string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken)
    {
        var user = await FindAsync(userId);

        // Chuẩn hoá về tên role thật (không phân biệt hoa thường) và kiểm tra tồn tại.
        var desired = new List<string>();
        foreach (var name in roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var role = await roleManager.FindByNameAsync(name)
                ?? throw new ValidationException([new ValidationFailure("Roles", $"Role '{name}' không tồn tại.")]);
            desired.Add(role.Name!);
        }

        var current = await userManager.GetRolesAsync(user);

        if (current.Contains(Roles.Administrator) && !desired.Contains(Roles.Administrator))
        {
            var administrators = await userManager.GetUsersInRoleAsync(Roles.Administrator);
            if (administrators.Count <= 1)
            {
                throw new ValidationException([new ValidationFailure("Roles", "Hệ thống phải còn ít nhất một Administrator.")]);
            }
        }

        var toRemove = current.Except(desired).ToList();
        var toAdd = desired.Except(current).ToList();

        if (toRemove.Count > 0) EnsureSucceeded(await userManager.RemoveFromRolesAsync(user, toRemove));
        if (toAdd.Count > 0) EnsureSucceeded(await userManager.AddToRolesAsync(user, toAdd));

        permissionService.InvalidateCache();
    }

    private async Task<ApplicationUser> FindAsync(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        Guard.Against.NotFound(id, user);
        return user;
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new ValidationException(result.Errors.Select(e => new ValidationFailure("Roles", e.Description)));
        }
    }
}
