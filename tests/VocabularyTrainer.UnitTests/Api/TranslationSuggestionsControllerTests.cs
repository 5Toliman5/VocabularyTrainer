using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using VocabularyTrainer.Api.Contract.Translations;
using VocabularyTrainer.Api.Controllers;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests.ApiTests;

public sealed class TranslationSuggestionsControllerTests
{
	[Theory]
	[InlineData("", "en", "ru")]
	[InlineData(" ", "en", "ru")]
	[InlineData("house", "", "ru")]
	[InlineData("house", "en", "")]
	[InlineData("house", "12345678901", "ru")]
	public async Task InvalidRequestsNeverReachProvider(string text, string source, string target)
	{
		var provider = Substitute.For<ITranslationSuggestions>();
		var controller = new TranslationSuggestionsController(provider);

		var result = await controller.Find(new TranslationLookupRequest(text, source, target), CancellationToken.None);

		Assert.IsType<BadRequestResult>(result);
		await provider.DidNotReceiveWithAnyArgs().FindAsync(default!, default!, default!, default);
	}

	[Fact]
	public async Task ProviderFailureReturnsUnavailable()
	{
		var provider = Substitute.For<ITranslationSuggestions>();
		provider.FindAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromException<IReadOnlyList<TranslationSuggestion>>(new HttpRequestException()));
		var controller = new TranslationSuggestionsController(provider);

		var result = await controller.Find(new TranslationLookupRequest("house", "en", "ru"), CancellationToken.None);

		Assert.Equal(503, Assert.IsType<StatusCodeResult>(result).StatusCode);
	}

	[Fact]
	public async Task SuccessPreservesMeaningAndSource()
	{
		var provider = Substitute.For<ITranslationSuggestions>();
		provider.FindAsync("garden", "en", "de", Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<TranslationSuggestion>>([new("Garten", "plants", "https://www.wikidata.org/entity/L4092", true)]));
		var controller = new TranslationSuggestionsController(provider);

		var result = await controller.Find(new TranslationLookupRequest("garden", "en", "de", IncludeApproximate: true), CancellationToken.None);

		var options = Assert.IsAssignableFrom<IEnumerable<TranslationSuggestionResponse>>(Assert.IsType<OkObjectResult>(result).Value);
		var option = Assert.Single(options);
		Assert.Equal("Garten", option.Text);
		Assert.Equal("plants", option.Meaning);
		Assert.Equal("https://www.wikidata.org/entity/L4092", option.SourceUrl);
		Assert.True(option.IsApproximate);
	}

	[Fact]
	public async Task OlderClientsDoNotReceiveApproximateOptions()
	{
		var provider = Substitute.For<ITranslationSuggestions>();
		provider.FindAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Task.FromResult<IReadOnlyList<TranslationSuggestion>>([new("дом", "building", "https://www.wikidata.org/entity/L4092", true)]));
		var controller = new TranslationSuggestionsController(provider);

		var result = await controller.Find(new TranslationLookupRequest("Haus", "de", "ru"), CancellationToken.None);

		var options = Assert.IsAssignableFrom<IEnumerable<TranslationSuggestionResponse>>(Assert.IsType<OkObjectResult>(result).Value);
		Assert.Empty(options);
	}
}
