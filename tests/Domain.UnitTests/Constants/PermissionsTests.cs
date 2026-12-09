using AppEng.Domain.Constants;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Domain.UnitTests.Constants;

public class PermissionsTests
{
    [Test]
    public void AllShouldContainEveryDeclaredPermission()
    {
        Permissions.All.ShouldContain(Permissions.Users.View);
        Permissions.All.ShouldContain(Permissions.Roles.Delete);
        Permissions.All.ShouldContain(Permissions.Vocabulary.Create);
        Permissions.All.ShouldContain(Permissions.Lessons.Update);
        Permissions.All.ShouldNotContain(Permissions.ClaimType);
    }

    [Test]
    public void PermissionsShouldBeUniqueAndFollowModuleActionConvention()
    {
        Permissions.All.Distinct().Count().ShouldBe(Permissions.All.Count);
        Permissions.All.ShouldAllBe(p => System.Text.RegularExpressions.Regex.IsMatch(p, "^[A-Z][A-Za-z]+\\.[A-Z][A-Za-z]+$"));
    }

    [Test]
    public void ExistsAndGroupOfShouldWork()
    {
        Permissions.Exists(Permissions.Roles.View).ShouldBeTrue();
        Permissions.Exists("Unknown.Permission").ShouldBeFalse();
        Permissions.GroupOf(Permissions.Vocabulary.Delete).ShouldBe("Vocabulary");
    }
}
