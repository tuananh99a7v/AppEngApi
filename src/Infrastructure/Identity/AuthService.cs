using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Models;
using AppEng.Domain.Constants;
using AppEng.Infrastructure.Data;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ValidationException = AppEng.Application.Common.Exceptions.ValidationException;

namespace AppEng.Infrastructure.Identity;

public sealed class AuthService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext db,
    JwtTokenGenerator tokenGenerator,
    IOptions<JwtOptions> options,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    private const string RotatedReason = "rotated";

    public async Task<AuthTokens> RegisterAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = new ApplicationUser { UserName = email, Email = email };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new ValidationException(result.Errors.Select(e => new ValidationFailure(PropertyOf(e.Code), e.Description)));
        }

        await userManager.AddToRoleAsync(user, Roles.Learner);

        return await IssueTokensAsync(user, Guid.NewGuid(), cancellationToken);
    }

    public async Task<AuthTokens> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        // Mọi trường hợp thất bại đều trả 401 giống nhau để không lộ email nào có tồn tại.
        var user = await userManager.FindByEmailAsync(email) ?? throw new UnauthorizedAccessException();

        if (await userManager.IsLockedOutAsync(user))
        {
            throw new UnauthorizedAccessException();
        }

        if (!await userManager.CheckPasswordAsync(user, password))
        {
            await userManager.AccessFailedAsync(user); // đủ số lần sai sẽ bị khoá tạm
            throw new UnauthorizedAccessException();
        }

        await userManager.ResetAccessFailedCountAsync(user);

        return await IssueTokensAsync(user, Guid.NewGuid(), cancellationToken);
    }

    public async Task<AuthTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var hash = Hash(refreshToken);

        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken)
            ?? throw new UnauthorizedAccessException();

        if (stored.RevokedAt is not null)
        {
            if (stored.RevokedReason == RotatedReason)
            {
                // Token đã được đổi sang token mới mà vẫn bị gửi lại ⇒ có thể đã bị đánh cắp ⇒ huỷ cả phiên.
                logger.LogWarning("Refresh token reuse detected for user {UserId}, family {FamilyId}", stored.UserId, stored.FamilyId);
                await RevokeFamilyAsync(stored.FamilyId, "reuse-detected", cancellationToken);
            }

            // Đã logout / bị thu hồi vì lý do khác: chỉ từ chối.
            throw new UnauthorizedAccessException();
        }

        if (stored.ExpiresAt <= now)
        {
            throw new UnauthorizedAccessException();
        }

        var user = await userManager.FindByIdAsync(stored.UserId);
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            await RevokeFamilyAsync(stored.FamilyId, "user-unavailable", cancellationToken);
            throw new UnauthorizedAccessException();
        }

        stored.RevokedAt = now;
        stored.RevokedReason = RotatedReason;

        return await IssueTokensAsync(user, stored.FamilyId, cancellationToken);
    }

    public async Task LogoutAsync(string userId, string refreshToken, CancellationToken cancellationToken)
    {
        var hash = Hash(refreshToken);

        var familyId = await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.UserId == userId)
            .Select(t => (Guid?)t.FamilyId)
            .SingleOrDefaultAsync(cancellationToken);

        // Idempotent: token không có / không thuộc user thì coi như đã đăng xuất.
        if (familyId is not null)
        {
            await RevokeFamilyAsync(familyId.Value, "logout", cancellationToken);
        }
    }

    public async Task LogoutAllAsync(string userId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedReason, "logout-all"), cancellationToken);
    }

    private async Task<AuthTokens> IssueTokensAsync(ApplicationUser user, Guid familyId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, accessExpiresAt) = tokenGenerator.CreateAccessToken(user, roles);

        var refreshToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(64));
        var refreshExpiresAt = now.AddDays(options.Value.RefreshTokenDays);

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            TokenHash = Hash(refreshToken),
            FamilyId = familyId,
            CreatedAt = now,
            ExpiresAt = refreshExpiresAt,
        });

        await db.SaveChangesAsync(cancellationToken);

        return new AuthTokens(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt);
    }

    private async Task RevokeFamilyAsync(Guid familyId, string reason, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        await db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedReason, reason), cancellationToken);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string PropertyOf(string identityErrorCode) => identityErrorCode switch
    {
        _ when identityErrorCode.StartsWith("Password", StringComparison.Ordinal) => "Password",
        "DuplicateUserName" or "DuplicateEmail" or "InvalidEmail" or "InvalidUserName" => "Email",
        _ => string.Empty,
    };
}
