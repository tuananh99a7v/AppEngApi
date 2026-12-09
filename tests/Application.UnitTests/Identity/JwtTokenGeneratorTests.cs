using AppEng.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Application.UnitTests.Identity;

public class JwtTokenGeneratorTests
{
    private static readonly JwtOptions Options = new()
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        SigningKey = "unit-test-signing-key-0123456789abcdef",
        AccessTokenMinutes = 15,
    };

    private static readonly ApplicationUser User = new() { Id = "user-1", Email = "a@b.c", UserName = "a@b.c" };

    private static (string Token, DateTimeOffset ExpiresAt) CreateToken(params string[] roles)
        => new JwtTokenGenerator(Microsoft.Extensions.Options.Options.Create(Options), TimeProvider.System).CreateAccessToken(User, roles);

    [Test]
    public async Task TokenShouldValidateAndCarryIdentityClaims()
    {
        var (token, expiresAt) = CreateToken("Learner", "ContentEditor");

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, JwtTokenGenerator.CreateValidationParameters(Options));

        result.IsValid.ShouldBeTrue();
        result.ClaimsIdentity.FindFirst("sub")!.Value.ShouldBe("user-1");
        result.ClaimsIdentity.FindFirst("email")!.Value.ShouldBe("a@b.c");
        result.ClaimsIdentity.FindAll("role").Select(c => c.Value).ShouldBe(["Learner", "ContentEditor"], ignoreOrder: true);
        expiresAt.ShouldBeInRange(DateTimeOffset.UtcNow.AddMinutes(14), DateTimeOffset.UtcNow.AddMinutes(16));
    }

    [Test]
    public async Task TokenSignedWithAnotherKeyShouldBeRejected()
    {
        var (token, _) = CreateToken();
        var otherKey = new JwtOptions { Issuer = Options.Issuer, Audience = Options.Audience, SigningKey = "another-signing-key-0123456789abcdefgh" };

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, JwtTokenGenerator.CreateValidationParameters(otherKey));

        result.IsValid.ShouldBeFalse();
    }

    [Test]
    public async Task TokenForAnotherAudienceShouldBeRejected()
    {
        var (token, _) = CreateToken();
        var otherAudience = new JwtOptions { Issuer = Options.Issuer, Audience = "someone-else", SigningKey = Options.SigningKey };

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, JwtTokenGenerator.CreateValidationParameters(otherAudience));

        result.IsValid.ShouldBeFalse();
    }
}
