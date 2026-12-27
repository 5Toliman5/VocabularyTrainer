using Common.Wrappers;
using NSubstitute;
using VocabularyTrainer.Application.Services;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;

namespace VocabularyTrainer.UnitTests;

public class PronunciationServiceTests
{
	private readonly IWordRepository _words = Substitute.For<IWordRepository>();
	private readonly IPronunciationCatalog _catalog = Substitute.For<IPronunciationCatalog>();
	private readonly IPronunciationAssetRepository _assets = Substitute.For<IPronunciationAssetRepository>();
	private readonly IPronunciationRequestRepository _requests = Substitute.For<IPronunciationRequestRepository>();

	private PronunciationService CreateService() => new(_words, _catalog, _assets, _requests);

	[Fact]
	public async Task MissingWordNeverChecksSharedStorage()
	{
		var result = await CreateService().GetAsync(4, 12, CancellationToken.None);
		Assert.Equal(ResultErrorKind.NotFound, result.ErrorKind);
		_catalog.DidNotReceiveWithAnyArgs().Describe(default!, default!, default!);
	}

	[Theory]
	[InlineData("unknown", "pronunciation.language_missing")]
	[InlineData("", "pronunciation.language_missing")]
	[InlineData("fr", "pronunciation.language_unsupported")]
	public async Task InvalidLanguageNeverChecksSharedStorage(string language, string errorCode)
	{
		_words.GetByIdAsync(4, 12).Returns(new WordDto { LanguageCode = language });
		var result = await CreateService().GetAsync(4, 12, CancellationToken.None);
		Assert.Equal(errorCode, result.ErrorCode);
		_catalog.DidNotReceiveWithAnyArgs().Describe(default!, default!, default!);
	}

	[Theory]
	[InlineData("en", "en-US", "af_heart")]
	[InlineData(" EN ", "en-US", "af_heart")]
	[InlineData("en-US", "en-US", "af_heart")]
	[InlineData("en-GB", "en-GB", "bf_emma")]
	[InlineData("de", "de-DE", "eva_k")]
	[InlineData("ru", "ru-RU", "xenia")]
	[InlineData("es", "es-ES", "ef_dora")]
	public async Task UsesCurrentOwnedWordAndItsLanguage(string language, string locale, string voice)
	{
		_words.GetByIdAsync(4, 12).Returns(new WordDto { Value = "sample", LanguageCode = language });
		var identity = PronunciationIdentity.Create("sample", locale, "engine", voice, "1", "wav-24k");
		var descriptor = new PronunciationAssetDescriptor(identity, locale, "engine", voice, "1", "wav-24k");
		_catalog.Describe("sample", locale, voice).Returns(Result<PronunciationAssetDescriptor>.Success(descriptor));
		_assets.GetReadyAsync(identity, Arg.Any<CancellationToken>()).Returns(new byte[] { 1, 2 });
		var result = await CreateService().GetAsync(4, 12, CancellationToken.None);
		Assert.True(result.Successful);
		Assert.Equal(new byte[] { 1, 2 }, result.Value);
		await _words.Received(1).GetByIdAsync(4, 12);
	}

	[Fact]
	public async Task MissingAssetQueuesAndReportsPending()
	{
		_words.GetByIdAsync(4, 12).Returns(new WordDto { Value = "book", LanguageCode = "en-US" });
		var identity = PronunciationIdentity.Create("book", "en-US", "kokoro", "af_heart", "1", "wav-24k");
		var descriptor = new PronunciationAssetDescriptor(identity, "en-US", "kokoro", "af_heart", "1", "wav-24k");
		_catalog.Describe("book", "en-US", "af_heart").Returns(Result<PronunciationAssetDescriptor>.Success(descriptor));
		_assets.GetReadyAsync(identity, Arg.Any<CancellationToken>()).Returns((byte[]?)null);
		_assets.GetStateAsync(identity, Arg.Any<CancellationToken>()).Returns(PronunciationAssetClaimKind.Missing);
		_requests.EnqueueAsync(4, identity.CacheKey, Arg.Any<CancellationToken>()).Returns(true);
		var result = await CreateService().GetAsync(4, 12, CancellationToken.None);
		Assert.Equal("pronunciation.pending", result.ErrorCode);
		await _requests.Received(1).EnqueueAsync(4, identity.CacheKey, Arg.Any<CancellationToken>());
	}
}
