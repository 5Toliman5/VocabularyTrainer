using Common.Wrappers;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using VocabularyTrainer.Application.Abstractions;
using VocabularyTrainer.Application.Services;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.DataAccess.SqlServer;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.Domain.Services;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class PronunciationSharedAudioTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task TwoUsersReuseAudioAndEditDoesNotReturnOldResult()
		{
			var firstUser = await db.CreateUserAsync();
			var secondUser = await db.CreateUserAsync();
			var firstDictionary = await db.CreateDictionaryAsync(firstUser, language: "en-US");
			var secondDictionary = await db.CreateDictionaryAsync(secondUser, language: "en-US");
			var firstWord = await db.CreateWordAsync(firstUser, firstDictionary, "book");
			var secondWord = await db.CreateWordAsync(secondUser, secondDictionary, "book");
			var catalog = Substitute.For<IPronunciationCatalog>();
			catalog.Describe(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(CreateDescriptor);
			var provider = Substitute.For<IPronunciationProvider>();
			provider.SynthesizeAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
				.Returns(call => Result<byte[]>.Success(AudioFor((string)call[1])));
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
				Assert.True(await worker.ProcessNextAsync(default));
				Assert.True(await worker.ProcessNextAsync(default));
			}

			await using (var scope = root.CreateAsyncScope())
			{
				var api = scope.ServiceProvider.GetRequiredService<IApiPronunciationService>();
				var first = await api.GetAsync(firstWord, firstUser, default);
				var second = await api.GetAsync(secondWord, secondUser, default);
				Assert.True(first.Successful);
				Assert.Equal(first.Value, second.Value);
				Assert.Equal(ResultErrorKind.NotFound, (await api.GetAsync(firstWord, secondUser, default)).ErrorKind);
			}

			await provider.Received(1).SynthesizeAsync(Arg.Any<int>(), "book", "en-US", "af_heart", Arg.Any<CancellationToken>());
			var word = await db.Run<IWordRepository, WordDto?>(words => words.GetByIdAsync(firstWord, firstUser));
			var edit = new UpdateWordRequest(firstWord, firstUser, "books", [new("книги")], word!.DateModified);
			Assert.True(await db.Run<IWordRepository, bool>(words => words.UpdateAsync(edit, "books")));

			await using (var scope = root.CreateAsyncScope())
			{
				var api = scope.ServiceProvider.GetRequiredService<IApiPronunciationService>();
				Assert.Equal("pronunciation.pending", (await api.GetAsync(firstWord, firstUser, default)).ErrorCode);
				Assert.True(await scope.ServiceProvider.GetRequiredService<IPronunciationWorkService>().ProcessNextAsync(default));
				var updated = await api.GetAsync(firstWord, firstUser, default);
				Assert.True(updated.Successful);
				Assert.Equal(AudioFor("books"), updated.Value);
			}

			var algorithm = await db.AlgorithmIdAsync(AlgorithmCodes.WeightBased);
			var dictionaryEdit = new UpdateDictionaryRequest(firstDictionary, firstUser, "German", "de", AlgorithmCodes.WeightBased);
			Assert.Equal(1, await db.Run<IDictionaryRepository, int>(repo => repo.UpdateAsync(dictionaryEdit, algorithm)));
			await using (var scope = root.CreateAsyncScope())
			{
				var api = scope.ServiceProvider.GetRequiredService<IApiPronunciationService>();
				Assert.Equal("pronunciation.pending", (await api.GetAsync(firstWord, firstUser, default)).ErrorCode);
				Assert.True(await scope.ServiceProvider.GetRequiredService<IPronunciationWorkService>().ProcessNextAsync(default));
				Assert.True((await api.GetAsync(firstWord, firstUser, default)).Successful);
			}

			await provider.Received(1).SynthesizeAsync(Arg.Any<int>(), "books", "de-DE", "eva_k", Arg.Any<CancellationToken>());
		}

		private static Result<PronunciationAssetDescriptor> CreateDescriptor(NSubstitute.Core.CallInfo call)
		{
			var text = (string)call[0];
			var locale = (string)call[1];
			var voice = (string)call[2];
			var identity = PronunciationIdentity.Create(text, locale, "engine", voice, "1", "wav-24k");
			return Result<PronunciationAssetDescriptor>.Success(new(identity, locale, "engine", voice, "1", "wav-24k"));
		}

		private static byte[] AudioFor(string text)
		{
			var bytes = new byte[44];
			bytes[0] = (byte)'R'; bytes[1] = (byte)'I'; bytes[2] = (byte)'F'; bytes[3] = (byte)'F';
			bytes[8] = (byte)'W'; bytes[9] = (byte)'A'; bytes[10] = (byte)'V'; bytes[11] = (byte)'E';
			bytes[43] = (byte)text.Length;
			return bytes;
		}
	}
}
