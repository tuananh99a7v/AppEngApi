using AppEng.Application.Language;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Application.UnitTests.Language;

public class LookupDisplayFormTests
{
    [TestCase("Resilient", "resilient", "resilient")] // bàn phím tự viết hoa chữ đầu
    [TestCase("NASA", "nasa", "NASA")]
    [TestCase("iPhone", "iphone", "iPhone")]
    [TestCase("New   York", "new york", "New York")]
    [TestCase("look up", "look up", "look up")]
    public void KeepsMeaningfulCapitalsOnly(string input, string key, string expected)
        => LookupWordQueryHandler.DisplayForm(input, key).ShouldBe(expected);
}
