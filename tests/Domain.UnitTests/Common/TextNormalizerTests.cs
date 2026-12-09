using AppEng.Domain.Common;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Domain.UnitTests.Common;

public class TextNormalizerTests
{
    [TestCase("  Look   UP ", "look up")]
    [TestCase("Resilient", "resilient")]
    public void Key_LowercasesAndCollapsesSpaces(string input, string expected) => TextNormalizer.Key(input).ShouldBe(expected);

    [TestCase("Kiên   Cường", "kien cuong")]
    [TestCase("Đường đi", "duong di")]
    [TestCase("quả táo", "qua tao")]
    public void Search_RemovesVietnameseDiacritics(string input, string expected) => TextNormalizer.Search(input).ShouldBe(expected);
}
