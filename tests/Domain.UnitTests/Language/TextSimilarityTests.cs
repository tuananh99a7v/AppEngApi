using AppEng.Domain.Language;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Domain.UnitTests.Language;

public class TextSimilarityTests
{
    [Test]
    public void IdenticalIgnoringCaseAndPunctuation_IsOne()
        => TextSimilarity.Score("she is RESILIENT", "She is resilient.").ShouldBe(1);

    [Test]
    public void Contractions_AreExpanded()
        => TextSimilarity.Score("I don't know", "I do not know.").ShouldBe(1);

    [Test]
    public void CompletelyDifferent_IsZero()
        => TextSimilarity.Score("apples are red", "the sky is blue").ShouldBe(0);

    [Test]
    public void PartialOverlap_IsBetween()
    {
        var score = TextSimilarity.Score("She is very strong", "She is resilient.");
        score.ShouldBeGreaterThan(0.3);
        score.ShouldBeLessThan(0.8);
    }

    [Test]
    public void Empty_IsZero() => TextSimilarity.Score("", "anything").ShouldBe(0);

    [Test]
    public void RepeatedWords_AreNotOverCounted()
        => TextSimilarity.Score("is is is is", "she is happy").ShouldBeLessThan(0.5);
}
