using AppEng.Domain.Language;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Domain.UnitTests.Language;

public class WordFormsTests
{
    [TestCase("resilient", "She is a resilient person.", "resilient")]
    [TestCase("study", "He studied all night.", "studied")]
    [TestCase("study", "She studies English.", "studies")]
    [TestCase("stop", "The bus stopped here.", "stopped")]
    [TestCase("make", "I'm making progress.", "making")]
    [TestCase("go", "They went home early.", "went")]
    [TestCase("box", "Put the boxes there.", "boxes")]
    [TestCase("give up", "He never gave up on his dream.", "gave up")]
    [TestCase("look up", "Looking   up words is easy.", "Looking   up")]
    [TestCase("child", "The children are playing.", "children")]
    [TestCase("happy", "She smiled happily.", "happily")]
    public void Find_MatchesInflectedForms(string term, string sentence, string expected)
    {
        var match = WordForms.Find(term, sentence);
        match.ShouldNotBeNull();
        sentence.Substring(match.Value.Index, match.Value.Length).ShouldBe(expected);
    }

    [TestCase("cat", "The category is wrong.")] // không khớp một phần của từ khác
    [TestCase("run", "I walk every day.")]
    [TestCase("give up", "He gave me a book.")]
    [TestCase("go", "This is a good idea.")]
    public void Find_DoesNotMatchOtherWords(string term, string sentence) => WordForms.Find(term, sentence).ShouldBeNull();

    [Test]
    public void Find_IsSafeForRegexCharacters() => WordForms.Find("c++", "I write c++ code").ShouldBe((8, 3));

    [Test]
    public void FormsOf_IncludesBaseForm() => WordForms.FormsOf("Resilient").ShouldContain("resilient");
}
