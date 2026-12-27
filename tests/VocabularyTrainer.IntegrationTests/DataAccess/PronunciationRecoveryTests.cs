using Common.Wrappers;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Application.Services;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.DataAccess.SqlServer;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Services;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class PronunciationRecoveryTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task NeutralEnglishPreviouslyMarkedUnsupportedIsRequeuedOnRead()
		{
			var userId = await db.CreateUserAsync();
			var dictionaryId = await db.CreateDictionaryAsync(userId, language: "en");
			var wordId = await db.CreateWordAsync(userId, dictionaryId, "legacy-book");
			await SqlServerFixture.ExecuteAsync(db.ConnectionString, $"UPDATE dbo.PronunciationRequests SET Status=3, LastErrorCode='pronunciation.language_unsupported' WHERE WordId={wordId}");

			var identity = PronunciationIdentity.Create("legacy-book", "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var descriptor = new PronunciationAssetDescriptor(identity, "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var catalog = Substitute.For<IPronunciationCatalog>();
			catalog.Describe("legacy-book", "en-US", "af_heart").Returns(Result<PronunciationAssetDescriptor>.Success(descriptor));
			var provider = Substitute.For<IPronunciationProvider>();
			var wav = new byte[44];
			"RIFF"u8.CopyTo(wav);
			"WAVE"u8.CopyTo(wav.AsSpan(8));
			provider.SynthesizeAsync(Arg.Any<int>(), "legacy-book", "en-US", "af_heart", Arg.Any<CancellationToken>()).Returns(Result<byte[]>.Success(wav));
			var services = new ServiceCollection();
			services.AddSqlServerDataAccess(db.ConnectionString);
			services.AddSingleton(catalog);
			services.AddSingleton(provider);
			services.AddScoped<IPronunciationWorkService, PronunciationWorkService>();
			services.AddScoped<IApiPronunciationService, PronunciationService>();
			await using var root = services.BuildServiceProvider(validateScopes: true);
			await using var scope = root.CreateAsyncScope();
			var api = scope.ServiceProvider.GetRequiredService<IApiPronunciationService>();

			Assert.Equal("pronunciation.pending", (await api.GetAsync(wordId, userId, default)).ErrorCode);
			Assert.True(await scope.ServiceProvider.GetRequiredService<IPronunciationWorkService>().ProcessNextAsync(default));
			var result = await api.GetAsync(wordId, userId, default);
			Assert.True(result.Successful);
			Assert.Equal(wav, result.Value);
		}

		[Fact]
		public async Task UnavailableSourceDoesNotBlockWordAndRecoversAfterRetry()
		{
			var userId = await db.CreateUserAsync();
			var dictionaryId = await db.CreateDictionaryAsync(userId, language: "en-US");
			var wordId = await db.CreateWordAsync(userId, dictionaryId, "book");
			var identity = PronunciationIdentity.Create("book", "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var descriptor = new PronunciationAssetDescriptor(identity, "en-US", "kokoro", "af_heart", "1", "wav-24k");
			var catalog = Substitute.For<IPronunciationCatalog>();
			catalog.Describe("book", "en-US", "af_heart").Returns(Result<PronunciationAssetDescriptor>.Success(descriptor));
			var provider = Substitute.For<IPronunciationProvider>();
			var wav = new byte[44];
			"RIFF"u8.CopyTo(wav);
			"WAVE"u8.CopyTo(wav.AsSpan(8));
			provider.SynthesizeAsync(Arg.Any<int>(), "book", "en-US", "af_heart", Arg.Any<CancellationToken>())
				.Returns(Result<byte[]>.Failure("Unavailable", ResultErrorKind.Unknown, "pronunciation.unavailable"), Result<byte[]>.Success(wav));
			var services = new ServiceCollection();
			services.AddSqlServerDataAccess(db.ConnectionString);
			services.AddSingleton(catalog);
			services.AddSingleton(provider);
			services.AddScoped<IPronunciationWorkService, PronunciationWorkService>();
			services.AddScoped<IApiPronunciationService, PronunciationService>();
			await using var root = services.BuildServiceProvider(validateScopes: true);

			await using (var scope = root.CreateAsyncScope())
			{
				var worker = scope.ServiceProvider.GetRequiredService<IPronunciationWorkService>();
				var api = scope.ServiceProvider.GetRequiredService<IApiPronunciationService>();
				Assert.True(await worker.ProcessNextAsync(default));
				Assert.Equal("pronunciation.unavailable", (await api.GetAsync(wordId, userId, default)).ErrorCode);
				Assert.False(await worker.ProcessNextAsync(default));
			}

			var keyHex = Convert.ToHexString(identity.CacheKey);
			await SqlServerFixture.ExecuteAsync(db.ConnectionString, $"""
				UPDATE dbo.PronunciationRequests SET NextAttemptUtc=DATEADD(second,-1,SYSUTCDATETIME()) WHERE WordId={wordId};
				UPDATE dbo.PronunciationAssets SET NextAttemptUtc=DATEADD(second,-1,SYSUTCDATETIME()) WHERE CacheKey=0x{keyHex};
				""");
			await using (var scope = root.CreateAsyncScope())
			{
				Assert.True(await scope.ServiceProvider.GetRequiredService<IPronunciationWorkService>().ProcessNextAsync(default));
				var result = await scope.ServiceProvider.GetRequiredService<IApiPronunciationService>().GetAsync(wordId, userId, default);
				Assert.True(result.Successful);
				Assert.Equal(wav, result.Value);
			}

			var reviews = await SqlServerFixture.ScalarAsync<int>(db.ConnectionString, $"SELECT COUNT(*) FROM dbo.TrainingReviews WHERE WordId={wordId}");
			Assert.Equal(0, reviews);
		}
	}
}
