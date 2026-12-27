using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Models.Pronunciation;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class PronunciationRequestRepositoryTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task WorkersClaimOnceAndEditFencesStaleWorkUnderSnapshot()
		{
			await SqlServerFixture.ExecuteAsync(db.ConnectionString, "ALTER DATABASE CURRENT SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE");
			var userId = await db.CreateUserAsync();
			var dictionaryId = await db.CreateDictionaryAsync(userId, language: "en-US");
			var wordId = await db.CreateWordAsync(userId, dictionaryId, "book");
			var first = db.Run<IPronunciationRequestRepository, PronunciationRequestLease?>(repo => repo.ClaimAsync(default));
			var second = db.Run<IPronunciationRequestRepository, PronunciationRequestLease?>(repo => repo.ClaimAsync(default));
			var results = await Task.WhenAll(first, second);
			var lease = Assert.Single(results, item => item is not null)!;
			Assert.Equal((wordId, userId), (lease.WordId, lease.UserId));

			var identity = PronunciationIdentity.Create("book", "en-US", "kokoro", "af_heart", "1", "wav-24k");
			Assert.True(await db.Run<IPronunciationRequestRepository, bool>(repo => repo.SetDesiredKeyAsync(lease, identity.CacheKey, default)));
			await db.Run<IPronunciationRequestRepository>(repo => repo.EnqueueAsync(wordId, identity.CacheKey, default));

			var word = await db.Run<IWordRepository, WordDto?>(words => words.GetByIdAsync(wordId, userId));
			var request = new UpdateWordRequest(wordId, userId, "books", [new("книги")], word!.DateModified);
			Assert.True(await db.Run<IWordRepository, bool>(words => words.UpdateAsync(request, "books")));
			Assert.False(await db.Run<IPronunciationRequestRepository, bool>(repo => repo.FinishAsync(lease, 2, null, null, default)));
			var revised = await db.Run<IPronunciationRequestRepository, PronunciationRequestLease?>(repo => repo.ClaimAsync(default));
			Assert.NotNull(revised);
			Assert.Equal(lease.Revision + 1, revised.Revision);
		}
	}
}
