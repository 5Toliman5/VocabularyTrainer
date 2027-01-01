using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Domain.Models;
using VocabularyTrainer.Domain.Repositories;
using VocabularyTrainer.IntegrationTests.Support;

namespace VocabularyTrainer.IntegrationTests.DatabaseTests
{
	public class MigrationTests(SqlServerFixture server)
	{
		private const string LegacySchema = """
			CREATE TABLE dbo.Users (ID INT IDENTITY PRIMARY KEY, Name NVARCHAR(50) NOT NULL UNIQUE,
				Login NVARCHAR(50) NULL, Password NVARCHAR(50) NULL, Info NVARCHAR(200) NULL);
			CREATE TABLE dbo.Dictionaries (ID INT IDENTITY PRIMARY KEY, UserId INT NOT NULL REFERENCES dbo.Users(ID),
				Name NVARCHAR(50) NOT NULL, LanguageCode NVARCHAR(10) NULL);
			CREATE TABLE dbo.Words (ID INT IDENTITY PRIMARY KEY, Value NVARCHAR(200) NOT NULL, Translation NVARCHAR(500) NULL);
			CREATE TABLE dbo.UserWords (UserId INT NOT NULL REFERENCES dbo.Users(ID),
				DictionaryId INT NOT NULL REFERENCES dbo.Dictionaries(ID), WordId INT NOT NULL REFERENCES dbo.Words(ID),
				Weight INT NOT NULL, DateAdded DATETIME2 NOT NULL, DateModified DATETIME2 NOT NULL);

			INSERT dbo.Users (Name, Login, Password) VALUES (N'Old user', N'old', N'secret');
			INSERT dbo.Dictionaries (UserId, Name, LanguageCode) VALUES (1, N'English', N'en');
			INSERT dbo.Words (Value, Translation) VALUES (N'House', N'дом');
			INSERT dbo.UserWords VALUES (1, 1, 1, 7, '2024-01-02', '2024-01-03');
			""";

		private const string Sm2Removal = "012_remove_sm2.sql";

		// Renames what the scripts before it created, so they are not run again once it is applied.
		private const string DeckRename = "016_rename_dictionaries_to_decks.sql";

		private static readonly string[] EarlierMigrations =
		[
			"001_phase1.sql", "002_auth.sql", "003_words_cascade_on_dictionary_delete.sql",
			"004_training_reviews.sql", "005_dictionary_color.sql",
			"006_review_undo_daily_limit.sql", "007_dictionary_card_back.sql",
			"008_pronunciation.sql",
			"009_review_history.sql",
			"010_fsrs.sql",
			"011_listening_targets.sql",
			Sm2Removal,
			"013_leitner.sql",
			"014_reminders.sql",
			"015_deck_translation_language.sql",
		];

		[Fact]
		public async Task Migrations_KeepLegacyDataAndCanBeRerun()
		{
			var connectionString = await server.CreateEmptyDatabaseAsync();
			await SqlServerFixture.ExecuteAsync(connectionString, LegacySchema);

			await MigrateAsync(connectionString);
			await MigrateAsync(connectionString);
			await RenameAsync(connectionString);
			await RenameAsync(connectionString);

			Assert.Equal(0, await SqlServerFixture.ScalarAsync<int>(connectionString, """
				SELECT COUNT(*) FROM (
					SELECT name FROM sys.objects WHERE is_ms_shipped = 0
					UNION ALL SELECT i.name FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
					UNION ALL SELECT c.name FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id
				) AS named WHERE name LIKE N'%Dictiona%'
				"""));

			await using var services = DatabaseFixture.BuildServices(connectionString);
			await using var scope = services.CreateAsyncScope();
			var provider = scope.ServiceProvider;

			var user = await provider.GetRequiredService<IUserRepository>().GetByIdAsync(1);
			var deck = Assert.Single(await provider.GetRequiredService<IDeckRepository>().GetAllAsync(1));
			var word = Assert.Single(await provider.GetRequiredService<IWordRepository>().GetAllAsync(1));
			var weight = await provider.GetRequiredService<IWordWeightBasedParamsRepository>().GetAsync(word.Id, TargetKind.Recognition);

			Assert.Equal("Old user", user.DisplayName);
			Assert.Equal(AlgorithmCodes.WeightBased, deck.AlgorithmCode);
			Assert.Equal("House", word.Value);
			Assert.Equal("en", word.LanguageCode);
			Assert.Equal("дом", word.PrimaryTranslation);
			Assert.Equal(new DateTime(2024, 1, 2), word.DateAdded);
			Assert.Equal(7, weight.Weight);
		}

		[Fact]
		public async Task TheDeckRename_IsHarmlessOnAFreshSchema()
		{
			var connectionString = await server.CreateDatabaseAsync();

			await RenameAsync(connectionString);

			var tables = await SqlServerFixture.ScalarAsync<int>(connectionString, "SELECT COUNT(*) FROM sys.tables");
			Assert.Equal(15, tables);
		}

		[Fact]
		public async Task TheSm2Removal_MovesItsDecksToFsrsAndKeepsTheWords()
		{
			var connectionString = await server.CreateEmptyDatabaseAsync();
			await SqlServerFixture.ExecuteAsync(connectionString, LegacySchema);
			foreach (var migration in EarlierMigrations.TakeWhile(name => name != Sm2Removal))
			{
				await SqlServerFixture.RunScriptAsync(connectionString, Path.Combine("Migrations", migration));
			}

			await SqlServerFixture.ExecuteAsync(connectionString, """
				UPDATE dbo.Dictionaries SET AlgorithmId = (SELECT ID FROM dbo.Algorithms WHERE Code = N'Sm2');
				INSERT dbo.WordSm2Params (WordId) SELECT ID FROM dbo.Words;
				""");
			await SqlServerFixture.RunScriptAsync(connectionString, Path.Combine("Migrations", Sm2Removal));

			Assert.Equal(1, await SqlServerFixture.ScalarAsync<int>(connectionString,
				"SELECT COUNT(*) FROM dbo.Dictionaries d JOIN dbo.Algorithms a ON a.ID = d.AlgorithmId WHERE a.Code = N'Fsrs'"));
			Assert.Equal(0, await SqlServerFixture.ScalarAsync<int>(connectionString, "SELECT COUNT(*) FROM dbo.Algorithms WHERE Code = N'Sm2'"));
			Assert.Equal(0, await SqlServerFixture.ScalarAsync<int>(connectionString, "SELECT COUNT(*) FROM sys.tables WHERE name = N'WordSm2Params'"));
			Assert.Equal(1, await SqlServerFixture.ScalarAsync<int>(connectionString, "SELECT COUNT(*) FROM dbo.Words"));
		}

		private static Task RenameAsync(string connectionString) =>
			SqlServerFixture.RunScriptAsync(connectionString, Path.Combine("Migrations", DeckRename));

		private static async Task MigrateAsync(string connectionString)
		{
			foreach (var migration in EarlierMigrations)
			{
				await SqlServerFixture.RunScriptAsync(connectionString, Path.Combine("Migrations", migration));
			}
		}
	}
}
