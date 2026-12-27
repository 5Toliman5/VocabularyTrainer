using VocabularyTrainer.Domain.Exceptions;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DataAccessTests
{
	public class PronunciationAtomicityTests(DatabaseFixture db) : IClassFixture<DatabaseFixture>
	{
		[Fact]
		public async Task WordCreationRollsBackWhenOutboxInsertFails()
		{
			var user = await db.CreateUserAsync();
			var dictionary = await db.CreateDictionaryAsync(user, language: "en-US");
			await SqlServerFixture.ExecuteAsync(db.ConnectionString, """
				CREATE TRIGGER dbo.FailPronunciationInsert ON dbo.PronunciationRequests AFTER INSERT AS
					THROW 50001, 'Synthetic outbox failure', 1;
				""");

			try
			{
				await Assert.ThrowsAsync<DatabaseException>(() => db.CreateWordAsync(user, dictionary, "rollback-test"));
				var words = await SqlServerFixture.ScalarAsync<int>(db.ConnectionString,
					$"SELECT COUNT(*) FROM dbo.Words WHERE DictionaryId={dictionary}");
				var requests = await SqlServerFixture.ScalarAsync<int>(db.ConnectionString, "SELECT COUNT(*) FROM dbo.PronunciationRequests");
				Assert.Equal(0, words);
				Assert.Equal(0, requests);
			}
			finally
			{
				await SqlServerFixture.ExecuteAsync(db.ConnectionString, "DROP TRIGGER dbo.FailPronunciationInsert");
			}
		}
	}
}
