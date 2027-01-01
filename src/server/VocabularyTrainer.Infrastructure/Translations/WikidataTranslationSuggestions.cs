using System.Net.Http.Json;
using System.Text.Json;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Infrastructure.Translations;

/// <summary>Looks up explicit sense-to-sense translations in Wikidata Lexemes.</summary>
public sealed class WikidataTranslationSuggestions(HttpClient client, bool allowApproximate = true) : ITranslationSuggestions
{
	private static readonly IReadOnlyDictionary<string, string> Languages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["en"] = "Q1860", ["ru"] = "Q7737", ["de"] = "Q188", ["es"] = "Q1321",
	};

	public static bool Supports(string language) => Languages.ContainsKey(Neutral(language));

	private static string Neutral(string language) => language.Split('-')[0];

	public async Task<IReadOnlyList<TranslationSuggestion>> FindAsync(string text, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken)
	{
		if (!Languages.TryGetValue(Neutral(sourceLanguage), out var source) || !Languages.TryGetValue(Neutral(targetLanguage), out var target))
			return [];

		var direct = await QueryAsync(text, sourceLanguage, targetLanguage, source, target, false, cancellationToken);
		if (direct.Count > 0) return direct;

		if (allowApproximate)
		{
			var approximate = await QueryAsync(text, sourceLanguage, targetLanguage, source, target, true, cancellationToken);
			if (approximate.Count > 0) return approximate;
		}

		var trimmed = text.Trim();
		if (trimmed.Length == 0) return [];
		var lowercase = char.ToLowerInvariant(trimmed[0]) + trimmed[1..];
		if (lowercase == trimmed) return [];

		direct = await QueryAsync(lowercase, sourceLanguage, targetLanguage, source, target, false, cancellationToken);
		if (direct.Count > 0) return direct;
		if (!allowApproximate) return [];

		return await QueryAsync(lowercase, sourceLanguage, targetLanguage, source, target, true, cancellationToken);
	}

	private async Task<IReadOnlyList<TranslationSuggestion>> QueryAsync(
		string text, string sourceLanguage, string targetLanguage, string source, string target, bool approximate, CancellationToken cancellationToken)
	{
		var literal = JsonSerializer.Serialize(text.Trim());
		var link = approximate
			? "?sense wdt:P5137 ?concept. ?translatedSense wdt:P5137 ?concept."
			: "?sense wdt:P5972 ?translatedSense.";
		var query = $$"""
			SELECT DISTINCT ?translation ?gloss ?lexeme WHERE {
			  ?lexeme dct:language wd:{{source}}; wikibase:lemma {{literal}}@{{Neutral(sourceLanguage)}}; ontolex:sense ?sense.
			  {{link}}
			  ?translatedLexeme dct:language wd:{{target}}; ontolex:sense ?translatedSense; wikibase:lemma ?translation.
			  FILTER(LANG(?translation) = "{{Neutral(targetLanguage).ToLowerInvariant()}}")
			  OPTIONAL { ?sense skos:definition ?gloss. FILTER(LANG(?gloss) = "en") }
			} ORDER BY ?translation LIMIT 30
			""";
		var url = "https://query.wikidata.org/sparql?format=json&query=" + Uri.EscapeDataString(query);
		using var request = new HttpRequestMessage(HttpMethod.Get, url);
		request.Headers.UserAgent.ParseAdd("VocabularyTrainer/1.0 (https://github.com/5Toliman5/VocabularyTrainer)");
		using var response = await client.SendAsync(request, cancellationToken);
		response.EnsureSuccessStatusCode();
		using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken)
			?? throw new InvalidDataException("Wikidata returned no result document.");
		var rows = document.RootElement.GetProperty("results").GetProperty("bindings");
		var suggestions = new List<TranslationSuggestion>();
		foreach (var row in rows.EnumerateArray())
		{
			var value = row.GetProperty("translation").GetProperty("value").GetString();
			var sourceUrl = row.GetProperty("lexeme").GetProperty("value").GetString();
			var meaning = row.TryGetProperty("gloss", out var gloss) ? gloss.GetProperty("value").GetString() : null;
			if (!string.IsNullOrWhiteSpace(value) && !string.IsNullOrWhiteSpace(sourceUrl))
				suggestions.Add(new TranslationSuggestion(value, meaning, sourceUrl, approximate));
		}

		return suggestions;
	}
}



