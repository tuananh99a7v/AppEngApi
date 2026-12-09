using AppEng.Application.Common.Behaviours;
using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using AppEng.Application.Common.Security;
using AppEng.Domain.Constants;
using Mediator;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Application.UnitTests.Common.Behaviours;

public class AuthorizationBehaviourTests
{
    [Authorize(Permission = Permissions.Vocabulary.Create)]
    public record ProtectedCommand : IRequest<int>;

    public record PublicCommand : IRequest<int>;

    private Mock<IUser> _user = null!;
    private Mock<IIdentityService> _identityService = null!;
    private Mock<IPermissionService> _permissionService = null!;

    [SetUp]
    public void Setup()
    {
        _user = new Mock<IUser>();
        _identityService = new Mock<IIdentityService>();
        _permissionService = new Mock<IPermissionService>();
    }

    private ValueTask<int> Run<TRequest>(TRequest request) where TRequest : IRequest<int>
        => new AuthorizationBehaviour<TRequest, int>(_user.Object, _identityService.Object, _permissionService.Object)
            .Handle(request, (_, _) => ValueTask.FromResult(42), CancellationToken.None);

    [Test]
    public async Task PublicRequestShouldPassWithoutChecks()
    {
        (await Run(new PublicCommand())).ShouldBe(42);

        _permissionService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task AnonymousUserShouldBeUnauthorized()
    {
        await Should.ThrowAsync<UnauthorizedAccessException>(async () => await Run(new ProtectedCommand()));
    }

    [Test]
    public async Task UserWithPermissionShouldPass()
    {
        _user.Setup(u => u.Id).Returns("u1");
        _permissionService.Setup(p => p.HasPermissionAsync("u1", Permissions.Vocabulary.Create, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        (await Run(new ProtectedCommand())).ShouldBe(42);
    }

    [Test]
    public async Task UserWithoutPermissionShouldBeForbidden()
    {
        _user.Setup(u => u.Id).Returns("u1");
        _permissionService.Setup(p => p.HasPermissionAsync("u1", It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await Should.ThrowAsync<ForbiddenAccessException>(async () => await Run(new ProtectedCommand()));
    }

    [Test]
    public async Task AdministratorShouldBypassAllChecks()
    {
        _user.Setup(u => u.Id).Returns("admin");
        _permissionService.Setup(p => p.IsAdministratorAsync("admin", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        (await Run(new ProtectedCommand())).ShouldBe(42);

        _permissionService.Verify(p => p.HasPermissionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
