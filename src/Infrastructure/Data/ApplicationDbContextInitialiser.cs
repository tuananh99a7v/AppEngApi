using AppEng.Domain.Constants;
using AppEng.Infrastructure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AppEng.Infrastructure.Data;

public static class InitialiserExtensions
{
    /// <summary>
    /// Development: áp migration + đồng bộ role/permission + seed user admin và dữ liệu mẫu.
    /// Môi trường khác: chỉ đồng bộ role/permission (migration do quy trình deploy chạy).
    /// </summary>
    public static async Task InitialiseDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();

        var initialiser = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitialiser>();

        if (app.Environment.IsDevelopment())
        {
            await initialiser.MigrateAsync();
        }

        await initialiser.SyncAuthorizationAsync();

        if (app.Environment.IsDevelopment())
        {
            await initialiser.SeedDevelopmentDataAsync();
        }
    }
}

public class ApplicationDbContextInitialiser
{
    /// <summary>Permission mặc định khi role được tạo lần đầu. Sau đó admin tự chỉnh qua API.</summary>
    private static readonly Dictionary<string, string[]> DefaultRolePermissions = new()
    {
        // Mỗi người tự quản lý kho từ của mình nên Learner có đủ quyền trên từ vựng (dữ liệu luôn lọc theo user).
        [Roles.ContentEditor] = [Permissions.Vocabulary.View, Permissions.Vocabulary.Create, Permissions.Vocabulary.Update, Permissions.Vocabulary.Delete, Permissions.Language.Use],
        [Roles.Learner] = [Permissions.Vocabulary.View, Permissions.Vocabulary.Create, Permissions.Vocabulary.Update, Permissions.Vocabulary.Delete, Permissions.Language.Use],
    };

    private readonly ILogger<ApplicationDbContextInitialiser> _logger;
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IConfiguration _configuration;

    public ApplicationDbContextInitialiser(ILogger<ApplicationDbContextInitialiser> logger, ApplicationDbContext context, UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, IConfiguration configuration)
    {
        _configuration = configuration;
        _logger = logger;
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task MigrateAsync()
    {
        try
        {
            // Áp dụng các migration còn thiếu (không xoá dữ liệu).
            // Thêm migration: dotnet tool run dotnet-ef migrations add <Tên> -p src/Infrastructure -s src/Web -o Data/Migrations
            await _context.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while migrating the database.");
            throw;
        }
    }

    /// <summary>
    /// Đảm bảo các role mặc định tồn tại và permission trong DB khớp với danh mục trong code:
    /// gỡ permission không còn trong danh mục; Administrator không cần permission (vượt qua mọi kiểm tra).
    /// </summary>
    public async Task SyncAuthorizationAsync()
    {
        foreach (var roleName in new[] { Roles.Administrator, Roles.ContentEditor, Roles.Learner })
        {
            if (await _roleManager.RoleExistsAsync(roleName)) continue;

            var role = new IdentityRole(roleName);
            await _roleManager.CreateAsync(role);

            if (DefaultRolePermissions.TryGetValue(roleName, out var defaults))
            {
                _context.RoleClaims.AddRange(defaults.Select(p =>
                    new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = Permissions.ClaimType, ClaimValue = p }));
            }

            _logger.LogInformation("Created role {Role}", roleName);
        }

        await _context.SaveChangesAsync();

        var administratorRoleId = await _context.Roles
            .Where(r => r.Name == Roles.Administrator)
            .Select(r => r.Id)
            .SingleAsync();

        var stale = (await _context.RoleClaims
                .Where(c => c.ClaimType == Permissions.ClaimType)
                .ToListAsync())
            .Where(c => c.RoleId == administratorRoleId || c.ClaimValue is null || !Permissions.Exists(c.ClaimValue))
            .ToList();

        if (stale.Count > 0)
        {
            _context.RoleClaims.RemoveRange(stale);
            await _context.SaveChangesAsync();
            _logger.LogInformation("Removed {Count} stale permission claims", stale.Count);
        }

        await BootstrapAdministratorAsync();
    }

    /// <summary>
    /// Production chưa có admin nào: cấp role Administrator cho user có email <c>Bootstrap:AdminEmail</c>
    /// (user phải tự đăng ký trước). Đã có admin thì bỏ qua.
    /// </summary>
    private async Task BootstrapAdministratorAsync()
    {
        var email = _configuration["Bootstrap:AdminEmail"];
        if (string.IsNullOrWhiteSpace(email)) return;

        if ((await _userManager.GetUsersInRoleAsync(Roles.Administrator)).Count > 0) return;

        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            _logger.LogWarning("Bootstrap admin {Email} not found — register that account first", email);
            return;
        }

        await _userManager.AddToRoleAsync(user, Roles.Administrator);
        _logger.LogInformation("Granted Administrator to bootstrap user {Email}", email);
    }

    public async Task SeedDevelopmentDataAsync()
    {
        try
        {
            // Default users (chỉ Development)
            var administrator = new ApplicationUser { UserName = "administrator@localhost", Email = "administrator@localhost" };

            if (_userManager.Users.All(u => u.UserName != administrator.UserName))
            {
                await _userManager.CreateAsync(administrator, "Administrator1!");
                await _userManager.AddToRolesAsync(administrator, [Roles.Administrator]);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while seeding the database.");
            throw;
        }
    }
}
