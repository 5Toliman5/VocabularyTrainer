using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class PronunciationOutboxTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task WordCreationAndEditingEnqueueAndDeletionCascades()
		{
			var userId = await db.CreateUserAsync();
			var dictionaryId = await db.CreateDictionaryAsync(userId, language: "en-US");
			var wordId = await db.CreateWordAsync(userId, dictionaryId, "book");
			var count = await SqlServerFixture.ScalarAsync<int>(db.ConnectionString,
				$"SELECT COUNT(*) FROM dbo.PronunciationRequests WHERE WordId = {wordId} AND Revision = 1 AND Status = 0");
			Assert.Equal(1, count);

			var word = await db.Run<IWordRepository, WordDto?>(words => words.GetByIdAsync(wordId, userId));
			var request = new UpdateWordRequest(wordId, userId, "books", [new("книги")], word!.DateModified);
			Assert.True(await db.Run<IWordRepository, bool>(words => words.UpdateAsync(request, "books")));

			var revision = await SqlServerFixture.ScalarAsync<long>(db.ConnectionString,
				$"SELECT Revision FROM dbo.PronunciationRequests WHERE WordId = {wordId}");
			Assert.Equal(2, revision);

			await db.Run<IWordRepository, int>(words => words.DeleteAsync(wordId, userId));
			var remaining = await SqlServerFixture.ScalarAsync<int>(db.ConnectionString,
				$"SELECT COUNT(*) FROM dbo.PronunciationRequests WHERE WordId = {wordId}");
			Assert.Equal(0, remaining);
		}
	}
}
