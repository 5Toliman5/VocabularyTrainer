using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.Infrastructure.Translations;

public sealed class WiktionaryTranslationSuggestions(HttpClient client) : ITranslationSuggestions
{
	private static readonly IReadOnlyDictionary<string, string> Languages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["en"] = "English", ["ru"] = "Russian", ["de"] = "German", ["es"] = "Spanish",
	};
	private static readonly Regex LanguageHeading = new(@"^==\s*([^=]+?)\s*==\s*$", RegexOptions.Compiled);
	private static readonly Regex Top = new(@"\{\{trans-top(?:-see)?\|([^|{}]*)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
	private static readonly Regex Translation = new(@"\{\{t{1,2}\+?\|([^|{}]+)\|([^|{}]+)(?:\|[^{}]*)?\}\}", RegexOptions.Compiled | RegexOptions.IgnoreCase);

	public async Task<IReadOnlyList<TranslationSuggestion>> FindAsync(string text, string sourceLanguage, string targetLanguage, CancellationToken cancellationToken)
	{
		var source = sourceLanguage.Split('-')[0];
		var target = targetLanguage.Split('-')[0];
		if (!Languages.TryGetValue(source, out var language) || !Languages.ContainsKey(target)) return [];

		var word = text.Trim();
		if (word.Length == 0) return [];
		var results = await FindWordAsync(word, language, target, cancellationToken);
		if (results.Count > 0) return results;

		var lower = char.ToLowerInvariant(word[0]) + word[1..];
		if (lower != word)
		{
			results = await FindWordAsync(lower, language, target, cancellationToken);
			if (results.Count > 0) return results;
		}

		if (source.Equals("en", StringComparison.OrdinalIgnoreCase)) return [];
		return await new WikidataTranslationSuggestions(client, allowApproximate: false)
			.FindAsync(word, sourceLanguage, targetLanguage, cancellationToken);
	}

	private async Task<IReadOnlyList<TranslationSuggestion>> FindWordAsync(string word, string language, string target, CancellationToken cancellationToken)
	{
		var page = await GetPageAsync(word, cancellationToken);
		if (page is null) return [];

		var section = Section(page.Value.Content, language);
		var sourceUrl = "https://en.wiktionary.org/wiki/" + Uri.EscapeDataString(page.Value.Title.Replace(' ', '_'));
		var results = new List<TranslationSuggestion>();
		if (section.Contains("{{see translation subpage", StringComparison.OrdinalIgnoreCase))
		{
			var subpage = await GetPageAsync(page.Value.Title + "/translations", cancellationToken);
			if (subpage is not null) AddTranslations(results, Section(subpage.Value.Content, language), target, sourceUrl);
		}

		AddTranslations(results, section, target, sourceUrl);
		return results.Take(30).ToArray();
	}

	private async Task<(string Title, string Content)?> GetPageAsync(string title, CancellationToken cancellationToken)
	{
		var url = "https://en.wiktionary.org/w/api.php?action=query&prop=revisions&rvprop=content&rvslots=main&formatversion=2&format=json&redirects=1&titles=" + Uri.EscapeDataString(title);
		using var request = new HttpRequestMessage(HttpMethod.Get, url);
		request.Headers.UserAgent.ParseAdd("VocabularyTrainer/1.0 (https://github.com/5Toliman5/VocabularyTrainer)");
		using var response = await client.SendAsync(request, cancellationToken);
		response.EnsureSuccessStatusCode();
		using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken)
			?? throw new InvalidDataException("Wiktionary returned no result document.");
		if (document.RootElement.TryGetProperty("error", out _)) throw new HttpRequestException("Wiktionary returned an API error.");
		var pages = document.RootElement.GetProperty("query").GetProperty("pages");
		var page = pages[0];
		if (!page.TryGetProperty("revisions", out var revisions) || revisions.GetArrayLength() == 0) return null;

		var content = revisions[0].GetProperty("slots").GetProperty("main").GetProperty("content").GetString();
		var resolvedTitle = page.GetProperty("title").GetString();
		if (content is null || resolvedTitle is null) return null;
		return (resolvedTitle, content);
	}

	private static string Section(string text, string language)
	{
		using var reader = new StringReader(text);
		var section = new System.Text.StringBuilder();
		var inside = false;
		while (reader.ReadLine() is { } line)
		{
			var heading = LanguageHeading.Match(line);
			if (heading.Success)
			{
				if (inside) break;
				inside = string.Equals(heading.Groups[1].Value, language, StringComparison.OrdinalIgnoreCase);
				continue;
			}

			if (inside) section.AppendLine(line);
		}

		return section.ToString();
	}

	private static void AddTranslations(List<TranslationSuggestion> results, string section, string target, string sourceUrl)
	{
		using var reader = new StringReader(section);
		string? meaning = null;
		var inTable = false;
		while (reader.ReadLine() is { } line)
		{
			var top = Top.Match(line);
			if (top.Success)
			{
				meaning = top.Groups[1].Value.Trim();
				if (meaning.Contains("[[") || meaning.Contains("{{")) meaning = null;
				inTable = true;
				continue;
			}

			if (line.Contains("{{trans-bottom", StringComparison.OrdinalIgnoreCase)) inTable = false;
			if (!inTable) continue;
			foreach (Match match in Translation.Matches(line))
			{
				if (!match.Groups[1].Value.Equals(target, StringComparison.OrdinalIgnoreCase)) continue;
				var value = match.Groups[2].Value.Trim();
				if (target.Equals("ru", StringComparison.OrdinalIgnoreCase)) value = value.Replace("\u0301", "");
				if (value.Length == 0 || value.Contains("[[") || results.Any(item => item.Text == value && item.Meaning == meaning)) continue;
				results.Add(new TranslationSuggestion(value, meaning, sourceUrl));
			}
		}
	}
}
