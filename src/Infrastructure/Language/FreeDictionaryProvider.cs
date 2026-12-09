using System.Net;
using System.Net.Http.Json;
using AppEng.Application.Common.Interfaces;
using AppEng.Domain.Enums;

namespace AppEng.Infrastructure.Language;

/// <summary>https://dictionaryapi.dev — miễn phí, không cần key. Dữ liệu Anh–Anh (định nghĩa, IPA, audio, ví dụ).</summary>
public class FreeDictionaryProvider(HttpClient http) : IDictionaryProvider
{
    private const string Service = "dictionary";
    private const int MaxDefinitionsPerMeaning = 2;
    private const int MaxSenses = 8;

    public Task<DictionaryEntry?> LookupAsync(string term, CancellationToken cancellationToken)
        => ExternalCall.RunAsync(Service, async () =>
        {
            using var response = await http.GetAsync(Uri.EscapeDataString(term), cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            ExternalCall.EnsureSuccess(Service, response);

            var entries = await response.Content.ReadFromJsonAsync<List<Entry>>(ExternalCall.Json, cancellationToken);
            return Map(term, entries ?? []);
        }, cancellationToken);

    internal static DictionaryEntry? Map(string term, IReadOnlyList<Entry> entries)
    {
        if (entries.Count == 0) return null;

        var phonetics = entries.SelectMany(e => e.Phonetics ?? []).ToList();
        var ipa = entries.Select(e => e.Phonetic).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p))
                  ?? phonetics.Select(p => p.Text).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
        var audio = phonetics.Select(p => p.Audio).Where(a => !string.IsNullOrWhiteSpace(a)).ToList();

        var meanings = entries.SelectMany(e => e.Meanings ?? []).ToList();
        var senses = meanings
            .SelectMany(m => (m.Definitions ?? [])
                .Where(d => !string.IsNullOrWhiteSpace(d.Definition))
                .Take(MaxDefinitionsPerMeaning)
                .Select(d => new DictionarySense(MapPartOfSpeech(m.PartOfSpeech), d.Definition!.Trim(), string.IsNullOrWhiteSpace(d.Example) ? null : d.Example.Trim())))
            .Take(MaxSenses)
            .ToList();

        var synonyms = meanings
            .SelectMany(m => (m.Synonyms ?? []).Concat((m.Definitions ?? []).SelectMany(d => d.Synonyms ?? [])))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();

        return new DictionaryEntry(
            Term: entries[0].Word ?? term,
            Ipa: ipa?.Trim(),
            AudioUrl: audio.FirstOrDefault(a => a!.Contains("-us.", StringComparison.OrdinalIgnoreCase)) ?? audio.FirstOrDefault(),
            Senses: senses,
            Synonyms: synonyms);
    }

    internal static PartOfSpeech MapPartOfSpeech(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "noun" => PartOfSpeech.Noun,
        "verb" => PartOfSpeech.Verb,
        "adjective" => PartOfSpeech.Adjective,
        "adverb" => PartOfSpeech.Adverb,
        "pronoun" => PartOfSpeech.Pronoun,
        "preposition" => PartOfSpeech.Preposition,
        "conjunction" => PartOfSpeech.Conjunction,
        "interjection" or "exclamation" => PartOfSpeech.Interjection,
        "phrase" => PartOfSpeech.Phrase,
        "idiom" => PartOfSpeech.Idiom,
        "phrasal verb" => PartOfSpeech.PhrasalVerb,
        _ => PartOfSpeech.Other,
    };

    internal record Entry(string? Word, string? Phonetic, List<Phonetic>? Phonetics, List<Meaning>? Meanings);

    internal record Phonetic(string? Text, string? Audio);

    internal record Meaning(string? PartOfSpeech, List<DefinitionItem>? Definitions, List<string>? Synonyms);

    internal record DefinitionItem(string? Definition, string? Example, List<string>? Synonyms);
}
