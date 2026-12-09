using AppEng.Application.Common.Interfaces;
using AppEng.Application.RoleManagement;
using AppEng.Domain.Constants;
using AppEng.Infrastructure.Data;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ValidationException = AppEng.Application.Common.Exceptions.ValidationException;

namespace AppEng.Infrastructure.Identity;

public sealed class RoleService(
    RoleManager<IdentityRole> roleManager,
    ApplicationDbContext db,
    IPermissionService permissionService) : IRoleService
{
    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking().OrderBy(r => r.Name).ToListAsync(cancellationToken);
        var claims = await db.RoleClaims.AsNoTracking()
            .Where(c => c.ClaimType == Permissions.ClaimType)
            .ToListAsync(cancellationToken);

        return roles
            .Select(r => ToDto(r, claims.Where(c => c.RoleId == r.Id).Select(c => c.ClaimValue!)))
            .ToList();
    }

    public async Task<RoleDto> GetRoleAsync(string id, CancellationToken cancellationToken)
    {
        var role = await FindAsync(id);
        var permissions = await db.RoleClaims.AsNoTracking()
            .Where(c => c.RoleId == role.Id && c.ClaimType == Permissions.ClaimType)
            .Select(c => c.ClaimValue!)
            .ToListAsync(cancellationToken);

        return ToDto(role, permissions);
    }

    public async Task<string> CreateRoleAsync(string name, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken)
    {
        if (await roleManager.RoleExistsAsync(name))
        {
            throw Invalid("Name", $"Role '{name}' đã tồn tại.");
        }

        var role = new IdentityRole(name);
        EnsureSucceeded(await roleManager.CreateAsync(role));

        await SetPermissionsAsync(role.Id, permissions, cancellationToken);

        return role.Id;
    }

    public async Task UpdateRoleAsync(string id, string name, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken)
    {
        var role = await FindAsync(id);

        if (role.Name == Roles.Administrator)
        {
            throw Invalid("Id", "Administrator là role hệ thống có mọi quyền, không thể sửa.");
        }

        if (!string.Equals(role.Name, name, StringComparison.Ordinal))
        {
            if (Roles.System.Contains(role.Name!))
            {
                throw Invalid("Name", $"Không thể đổi tên role hệ thống '{role.Name}'.");
            }

            var existing = await roleManager.FindByNameAsync(name);
            if (existing is not null && existing.Id != role.Id)
            {
                throw Invalid("Name", $"Role '{name}' đã tồn tại.");
            }

            EnsureSucceeded(await roleManager.SetRoleNameAsync(role, name));
            EnsureSucceeded(await roleManager.UpdateAsync(role));
        }

        await SetPermissionsAsync(role.Id, permissions, cancellationToken);
    }

    public async Task DeleteRoleAsync(string id, CancellationToken cancellationToken)
    {
        var role = await FindAsync(id);

        if (Roles.System.Contains(role.Name!))
        {
            throw Invalid("Id", $"Không thể xoá role hệ thống '{role.Name}'.");
        }

        EnsureSucceeded(await roleManager.DeleteAsync(role)); // xoá kèm gán role của user + permission (cascade)

        permissionService.InvalidateCache();
    }

    private async Task SetPermissionsAsync(string roleId, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken)
    {
        var desired = permissions.Where(Permissions.Exists).ToHashSet();

        var current = await db.RoleClaims
            .Where(c => c.RoleId == roleId && c.ClaimType == Permissions.ClaimType)
            .ToListAsync(cancellationToken);

        db.RoleClaims.RemoveRange(current.Where(c => !desired.Contains(c.ClaimValue!)));

        var currentValues = current.Select(c => c.ClaimValue!).ToHashSet();
        db.RoleClaims.AddRange(desired
            .Where(p => !currentValues.Contains(p))
            .Select(p => new IdentityRoleClaim<string> { RoleId = roleId, ClaimType = Permissions.ClaimType, ClaimValue = p }));

        await db.SaveChangesAsync(cancellationToken);

        permissionService.InvalidateCache();
    }

    private async Task<IdentityRole> FindAsync(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        Guard.Against.NotFound(id, role);
        return role;
    }

    private static RoleDto ToDto(IdentityRole role, IEnumerable<string> permissions)
    {
        var isSuperAdmin = role.Name == Roles.Administrator;
        var assigned = permissions.ToHashSet();

        return new RoleDto(
            role.Id,
            role.Name!,
            IsSystem: Roles.System.Contains(role.Name!),
            IsSuperAdmin: isSuperAdmin,
            Permissions: isSuperAdmin ? Permissions.All : Permissions.All.Where(assigned.Contains).ToList());
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new ValidationException(result.Errors.Select(e => new ValidationFailure("Name", e.Description)));
        }
    }

    private static ValidationException Invalid(string property, string message)
        => new([new ValidationFailure(property, message)]);
}
