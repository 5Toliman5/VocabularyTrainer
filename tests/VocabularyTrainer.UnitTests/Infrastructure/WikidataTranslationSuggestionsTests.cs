using System.Net;
using System.Text;
using VocabularyTrainer.Infrastructure.Translations;

namespace VocabularyTrainer.UnitTests.InfrastructureTests;

public sealed class WikidataTranslationSuggestionsTests
{
	[Fact]
	public async Task DirectOnlySearchDoesNotUseSharedConcepts()
	{
		var handler = new CaseHandler();
		var service = new WikidataTranslationSuggestions(new HttpClient(handler), allowApproximate: false);

		var result = await service.FindAsync("Haus", "de", "ru", CancellationToken.None);

		Assert.Empty(result);
		Assert.Equal(2, handler.Queries.Count);
		Assert.All(handler.Queries, query => Assert.Contains("wdt:P5972", query));
		Assert.All(handler.Queries, query => Assert.DoesNotContain("wdt:P5137", query));
	}

	[Fact]
	public async Task CapitalizedWordRetriesWithLowercaseAfterExactSearch()
	{
		var handler = new CaseHandler();
		var service = new WikidataTranslationSuggestions(new HttpClient(handler));

		var result = await service.FindAsync("Vulnerability", "en", "ru", CancellationToken.None);

		Assert.Equal("уязвимость", Assert.Single(result).Text);
		Assert.Equal(4, handler.Queries.Count);
		Assert.Contains("\"Vulnerability\"@en", handler.Queries[0]);
		Assert.Contains("\"vulnerability\"@en", handler.Queries[2]);
		Assert.True(result[0].IsApproximate);
	}

	[Fact]
	public async Task MissingDirectLinkFallsBackToClearlyMarkedSharedConcept()
	{
		var handler = new SequenceHandler();
		var service = new WikidataTranslationSuggestions(new HttpClient(handler));

		var result = await service.FindAsync("Haus", "de", "ru", CancellationToken.None);

		var option = Assert.Single(result);
		Assert.Equal("дом", option.Text);
		Assert.True(option.IsApproximate);
		Assert.Contains("wdt:P5972", handler.Queries[0]);
		Assert.Contains("wdt:P5137", handler.Queries[1]);
		Assert.Contains("LANG(?translation) = \"ru\"", handler.Queries[1]);
	}

	[Fact]
	public async Task MapsMeaningAndSourceAndUsesLanguageSpecificLookup()
	{
		var handler = new StubHandler("""
			{"results":{"bindings":[{"translation":{"value":"дом"},"gloss":{"value":"building"},"lexeme":{"value":"https://www.wikidata.org/entity/L512"}}]}}
			""");
		var service = new WikidataTranslationSuggestions(new HttpClient(handler));

		var result = await service.FindAsync("house", "en-US", "ru", CancellationToken.None);

		var suggestion = Assert.Single(result);
		Assert.Equal("дом", suggestion.Text);
		Assert.Equal("building", suggestion.Meaning);
		Assert.False(suggestion.IsApproximate);
		Assert.Equal("https://www.wikidata.org/entity/L512", suggestion.SourceUrl);
		var query = Uri.UnescapeDataString(handler.Url!);
		Assert.Contains("wd:Q1860", query);
		Assert.Contains("wd:Q7737", query);
		Assert.Contains("\"house\"@en", query);
	}

	[Fact]
	public async Task UnsupportedLanguageDoesNotCallSource()
	{
		var handler = new StubHandler("{}");
		var service = new WikidataTranslationSuggestions(new HttpClient(handler));

		var result = await service.FindAsync("house", "en", "fr", CancellationToken.None);

		Assert.Empty(result);
		Assert.Null(handler.Url);
	}

	[Fact]
	public async Task EscapesUserInputAsLiteral()
	{
		var handler = new StubHandler("""{"results":{"bindings":[]}}""");
		var service = new WikidataTranslationSuggestions(new HttpClient(handler));

		await service.FindAsync("a\" } ?s ?p ?o", "en", "ru", CancellationToken.None);

		Assert.Contains("a\\u0022 } ?s ?p ?o", Uri.UnescapeDataString(handler.Url!));
	}

	private sealed class StubHandler(string json) : HttpMessageHandler
	{
		public string? Url { get; private set; }

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Url = request.RequestUri!.ToString();
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
		}
	}

	private sealed class SequenceHandler : HttpMessageHandler
	{
		public List<string> Queries { get; } = [];

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Queries.Add(Uri.UnescapeDataString(request.RequestUri!.ToString()));
			var json = Queries.Count == 1
				? """{"results":{"bindings":[]}}"""
				: """{"results":{"bindings":[{"translation":{"value":"дом"},"gloss":{"value":"building"},"lexeme":{"value":"https://www.wikidata.org/entity/L512"}}]}}""";
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
		}
	}

	private sealed class CaseHandler : HttpMessageHandler
	{
		public List<string> Queries { get; } = [];

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Queries.Add(Uri.UnescapeDataString(request.RequestUri!.ToString()));
			var json = Queries.Count == 4
				? """{"results":{"bindings":[{"translation":{"value":"уязвимость"},"lexeme":{"value":"https://www.wikidata.org/entity/L1"}}]}}"""
				: """{"results":{"bindings":[]}}""";
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
		}
	}
}

