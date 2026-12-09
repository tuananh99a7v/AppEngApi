using AppEng.Application.Common.Interfaces;
using AppEng.Application.Practice;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Application.UnitTests.Language;

public class PracticeScoringTests
{
    private static GrammarIssue Issue(GrammarIssueKind kind) => new(0, 1, "m", [], "R", kind);

    [Test]
    public void Sentence_WithoutWord_IsZero() => PracticeScoring.Sentence(false, []).ShouldBe(0);

    [Test]
    public void Sentence_PerfectIs100() => PracticeScoring.Sentence(true, []).ShouldBe(100);

    [Test]
    public void Sentence_StyleIssuesAreFree() => PracticeScoring.Sentence(true, [Issue(GrammarIssueKind.Style)]).ShouldBe(100);

    [Test]
    public void Sentence_PenaltiesStack_WithFloor()
    {
        PracticeScoring.Sentence(true, [Issue(GrammarIssueKind.Grammar), Issue(GrammarIssueKind.Spelling)]).ShouldBe(55);
        PracticeScoring.Sentence(true, Enumerable.Repeat(Issue(GrammarIssueKind.Grammar), 10).ToList()).ShouldBe(10);
    }

    [Test]
    public void Translation_NearExact_Is100() => PracticeScoring.Translation(0.96, []).ShouldBe(100);

    [Test]
    public void Translation_UsesSimilarity_MinusHalfPenalty()
        => PracticeScoring.Translation(0.8, [Issue(GrammarIssueKind.Grammar)]).ShouldBe(68);

    [Test]
    public void Translation_NeverNegative()
        => PracticeScoring.Translation(0.1, Enumerable.Repeat(Issue(GrammarIssueKind.Grammar), 5).ToList()).ShouldBe(0);
}
