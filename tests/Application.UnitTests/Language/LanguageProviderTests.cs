using System.Net;
using AppEng.Application.Common.Exceptions;
using AppEng.Application.Common.Interfaces;
using AppEng.Domain.Enums;
using AppEng.Infrastructure.Language;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Application.UnitTests.Language;

public class LanguageProviderTests
{
    private static IOptions<LanguageOptions> Options(Action<LanguageOptions>? configure = null)
    {
        var o = new LanguageOptions();
        configure?.Invoke(o);
        return Microsoft.Extensions.Options.Options.Create(o);
    }

    [Test]
    public async Task FreeDictionary_MapsEntry()
    {
        const string json = """
            [{"word":"resilient","phonetic":"/rɪˈzɪliənt/",
              "phonetics":[{"text":"/rɪˈzɪliənt/","audio":"https://x/resilient-uk.mp3"},{"audio":"https://x/resilient-us.mp3"}],
              "meanings":[
                {"partOfSpeech":"adjective","definitions":[
                  {"definition":"Able to recover quickly.","example":"Babies are resilient.","synonyms":["tough"]},
                  {"definition":"Second.","synonyms":[]},
                  {"definition":"Third (dropped)."}],"synonyms":["hardy","Tough"]},
                {"partOfSpeech":"exclamation","definitions":[{"definition":"Wow."}]}]}]
            """;
        var http = new FakeHttp(_ => FakeHttp.Json(json));
        var entry = await new FreeDictionaryProvider(http.Client()).LookupAsync("resilient", CancellationToken.None);

        entry.ShouldNotBeNull();
        entry.Ipa.ShouldBe("/rɪˈzɪliənt/");
        entry.AudioUrl.ShouldBe("https://x/resilient-us.mp3");
        entry.Senses.Count.ShouldBe(3); // tối đa 2 nghĩa mỗi loại từ
        entry.Senses[0].ShouldBe(new DictionarySense(PartOfSpeech.Adjective, "Able to recover quickly.", "Babies are resilient."));
        entry.Senses[2].PartOfSpeech.ShouldBe(PartOfSpeech.Interjection);
        entry.Synonyms.ShouldBe(["hardy", "Tough"]); // bỏ trùng không phân biệt hoa thường
        http.Requests[0].Request.RequestUri!.ToString().ShouldBe("https://example.test/resilient");
    }

    [Test]
    public async Task FreeDictionary_NotFound_ReturnsNull()
    {
        var http = new FakeHttp(_ => FakeHttp.Json("""{"title":"No Definitions Found"}""", HttpStatusCode.NotFound));
        (await new FreeDictionaryProvider(http.Client()).LookupAsync("qwzx", CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task FreeDictionary_ServerError_ThrowsExternalServiceException()
    {
        var http = new FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.BadGateway));
        var ex = await Should.ThrowAsync<ExternalServiceException>(() => new FreeDictionaryProvider(http.Client()).LookupAsync("x", CancellationToken.None));
        ex.Service.ShouldBe("dictionary");
    }

    [Test]
    public async Task Google_SendsBatchWithKeyHeader_AndMapsResult()
    {
        var http = new FakeHttp(_ => FakeHttp.Json("""{"data":{"translations":[{"translatedText":"kiên cường"},{"translatedText":"xin chào"}]}}"""));
        var provider = new GoogleTranslationProvider(http.Client(), Options(o => o.Translation.GoogleApiKey = "test-key"));

        var result = await provider.TranslateAsync(["resilient", "hello"], "en", "vi", CancellationToken.None);

        result.ShouldBe(["kiên cường", "xin chào"]);
        http.Requests.Count.ShouldBe(1);
        http.Requests[0].Request.Headers.GetValues("X-Goog-Api-Key").ShouldBe(["test-key"]);
        http.Requests[0].Body!.ShouldContain("\"target\":\"vi\"");
    }

    [Test]
    public async Task Google_WithoutKey_IsNotConfigured()
    {
        var provider = new GoogleTranslationProvider(new FakeHttp(_ => throw new InvalidOperationException()).Client(), Options());
        var ex = await Should.ThrowAsync<ExternalServiceException>(() => provider.TranslateAsync(["a"], "en", "vi", CancellationToken.None));
        ex.NotConfigured.ShouldBeTrue();
    }

    [Test]
    public async Task Google_Forbidden_ThrowsExternalServiceException()
    {
        var http = new FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        var provider = new GoogleTranslationProvider(http.Client(), Options(o => o.Translation.GoogleApiKey = "k"));
        await Should.ThrowAsync<ExternalServiceException>(() => provider.TranslateAsync(["a"], "en", "vi", CancellationToken.None));
    }

    [Test]
    public async Task MyMemory_TranslatesEachText_KeepsOrder_AndDecodesHtml()
    {
        var http = new FakeHttp(req =>
        {
            var q = Uri.UnescapeDataString(req.RequestUri!.Query);
            var text = q.Contains("q=one") ? "m&#7897;t" : "hai , ba .";
            return FakeHttp.Json($$"""{"responseData":{"translatedText":"{{text}}"},"responseStatus":200}""");
        });
        var provider = new MyMemoryTranslationProvider(http.Client(), Options());

        var result = await provider.TranslateAsync(["one", "two"], "en", "vi", CancellationToken.None);

        result.ShouldBe(["một", "hai, ba."]);
        http.Requests.ShouldAllBe(r => r.Request.RequestUri!.Query.Contains("langpair=en%7Cvi") || r.Request.RequestUri!.Query.Contains("langpair=en|vi"));
    }

    [Test]
    public async Task MyMemory_QuotaExceeded_ThrowsExternalServiceException()
    {
        var http = new FakeHttp(_ => FakeHttp.Json("""{"responseData":{"translatedText":"MYMEMORY WARNING"},"responseStatus":"429"}"""));
        var provider = new MyMemoryTranslationProvider(http.Client(), Options());
        await Should.ThrowAsync<ExternalServiceException>(() => provider.TranslateAsync(["a"], "en", "vi", CancellationToken.None));
    }

    [Test]
    public async Task LanguageTool_MapsMatches_AndClassifiesKinds()
    {
        const string json = """
            {"matches":[
              {"message":"Possible spelling mistake.","offset":0,"length":4,"replacements":[{"value":"This"}],"rule":{"id":"MORFOLOGIK","issueType":"misspelling","category":{"id":"TYPOS"}}},
              {"message":"Agreement error.","offset":5,"length":3,"replacements":[{"value":"is"},{"value":"was"}],"rule":{"id":"AGR","issueType":"grammar","category":{"id":"GRAMMAR"}}},
              {"message":"Capitalize.","offset":0,"length":1,"replacements":[],"rule":{"id":"UPPER","issueType":"typographical","category":{"id":"CASING"}}},
              {"message":"Wordy.","offset":9,"length":4,"replacements":[],"rule":{"id":"STY","issueType":"style","category":{"id":"STYLE"}}}]}
            """;
        var http = new FakeHttp(_ => FakeHttp.Json(json));
        var checker = new LanguageToolGrammarChecker(http.Client(), Options());

        var issues = await checker.CheckAsync("Thsi are good", CancellationToken.None);

        issues.Select(i => i.Kind).ShouldBe([GrammarIssueKind.Spelling, GrammarIssueKind.Grammar, GrammarIssueKind.Punctuation, GrammarIssueKind.Style]);
        issues[1].Replacements.ShouldBe(["is", "was"]);
        http.Requests[0].Request.RequestUri!.ToString().ShouldBe("https://example.test/check");
        http.Requests[0].Body!.ShouldContain("language=en-US");
    }

    [Test]
    public async Task DisabledService_ThrowsNotConfigured()
    {
        ITranslationProvider disabled = Activator.CreateInstance(
            typeof(LanguageOptions).Assembly.GetType("AppEng.Infrastructure.Language.DisabledLanguageService")!, "translation") as ITranslationProvider
            ?? throw new InvalidOperationException();
        var ex = await Should.ThrowAsync<ExternalServiceException>(() => disabled.TranslateAsync(["a"], "en", "vi", CancellationToken.None));
        ex.NotConfigured.ShouldBeTrue();
    }
}
