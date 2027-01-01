using System.Net;
using System.Text;
using System.Text.Json;
using VocabularyTrainer.Infrastructure.Translations;

namespace VocabularyTrainer.UnitTests.InfrastructureTests;

public sealed class WiktionaryTranslationSuggestionsTests
{
	[Fact]
	public async Task UsesOnlyTranslationsInSourceLanguageAndPreservesMeanings()
	{
		var handler = new Pages(new Dictionary<string, string>
		{
			["danger"] = """
				==English==
				{{trans-top|exposure to harm}}
				* Russian: {{t+|ru|опа́сность|f}}, {{t+|ru|угро́за|f}}
				* German: {{t+|de|Gefahr|f}}
				{{trans-bottom}}
				==French==
				{{trans-top|other language}}
				* Russian: {{t+|ru|ошибка}}
				{{trans-bottom}}
				""",
		});
		var service = new WiktionaryTranslationSuggestions(new HttpClient(handler));

		var result = await service.FindAsync("danger", "en-GB", "ru", CancellationToken.None);

		Assert.Equal(["опасность", "угроза"], result.Select(item => item.Text));
		Assert.All(result, item => Assert.Equal("exposure to harm", item.Meaning));
		Assert.All(result, item => Assert.Equal("https://en.wiktionary.org/wiki/danger", item.SourceUrl));
	}

	[Fact]
	public async Task LoadsTranslationSubpageAndRetriesLowercase()
	{
		var handler = new Pages(new Dictionary<string, string>
		{
			["house"] = "==English==\n{{see translation subpage|Noun}}",
			["house/translations"] = "==English==\n{{trans-top-see|human abode|housing}}\n* Russian: {{t+|ru|дом|m}}\n{{trans-bottom}}",
		});
		var service = new WiktionaryTranslationSuggestions(new HttpClient(handler));

		var result = await service.FindAsync("House", "en", "ru", CancellationToken.None);

		var option = Assert.Single(result);
		Assert.Equal("дом", option.Text);
		Assert.Equal("human abode", option.Meaning);
		Assert.Contains("house/translations", handler.Requested);
	}

	[Fact]
	public async Task NonEnglishWithoutWiktionaryTranslationsUsesDirectWikidataLink()
	{
		var handler = new Pages(new Dictionary<string, string> { ["Haus"] = "==German==\n===Noun===" });
		var service = new WiktionaryTranslationSuggestions(new HttpClient(handler));

		var result = await service.FindAsync("Haus", "de", "en", CancellationToken.None);

		var option = Assert.Single(result);
		Assert.Equal("house", option.Text);
		Assert.False(option.IsApproximate);
		Assert.Contains("wdt:P5972", handler.WikidataQuery);
		Assert.DoesNotContain("wdt:P5137", handler.WikidataQuery);
	}

	[Fact]
	public async Task UnsupportedLanguageDoesNotContactSource()
	{
		var handler = new Pages([]);
		var service = new WiktionaryTranslationSuggestions(new HttpClient(handler));
		Assert.Empty(await service.FindAsync("house", "en", "fr", CancellationToken.None));
		Assert.Empty(handler.Requested);
	}

	private sealed class Pages(Dictionary<string, string> pages) : HttpMessageHandler
	{
		public List<string> Requested { get; } = [];
		public string WikidataQuery { get; private set; } = "";

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			if (request.RequestUri!.Host == "query.wikidata.org")
			{
				WikidataQuery = Uri.UnescapeDataString(request.RequestUri.Query);
				var data = """{"results":{"bindings":[{"translation":{"value":"house"},"lexeme":{"value":"https://www.wikidata.org/entity/L1"}}]}}""";
				return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(data, Encoding.UTF8, "application/json") });
			}

			var query = request.RequestUri!.Query;
			var title = Uri.UnescapeDataString(query[(query.LastIndexOf("titles=", StringComparison.Ordinal) + 7)..]);
			Requested.Add(title);
			object page = pages.TryGetValue(title, out var content)
				? new { title, revisions = new[] { new { slots = new { main = new { content } } } } }
				: new { title, missing = true };
			var json = JsonSerializer.Serialize(new { query = new { pages = new[] { page } } });
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
		}
	}
}
