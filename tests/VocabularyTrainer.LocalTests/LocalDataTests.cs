using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.DataAccess.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.Client.Core.Models;
using VocabularyTrainer.Client.Core.Services;
using VocabularyTrainer.Client.Local.Data;
using VocabularyTrainer.SharedScenarios;

namespace VocabularyTrainer.LocalTests;

// The database file of the local mode: first start, sharing, versions, copies.
public sealed class LocalDataTests : IAsyncDisposable
{
	private readonly LocalFolder _folder = new();

	[Fact]
	public async Task FirstStart_CreatesTheDatabaseAndAUserWithoutSigningIn()
	{
		var host = _folder.NewHost();
		await using var scope = host.CreateAsyncScope();
		var account = scope.ServiceProvider.GetRequiredService<IAccountClient>();

		Assert.True(await account.TryRestoreSessionAsync());

		Assert.Equal(Environment.UserName, account.CurrentUser!.DisplayName);
		Assert.Empty(await scope.ServiceProvider.GetRequiredService<IDecksClient>().GetAllAsync());
		Assert.Equal("wal", Read("PRAGMA journal_mode"));
		Assert.NotEqual(0L, Read("PRAGMA application_id"));
	}

	[Fact]
	public async Task TwoClients_SeeTheWorkOfEachOther()
	{
		var first = await _folder.OpenAsync();
		var second = await _folder.OpenAsync();
		var deck = await NewDeckAsync(first);

		var writes = Enumerable.Range(0, 20).Select(i => AddWordAsync(i % 2 == 0 ? first : second, deck, $"word {i}"));
		await Task.WhenAll(writes);

		Assert.Equal(20, (await first.Words.GetAllAsync()).Count);
		Assert.Equal(20, (await second.Words.GetAllAsync()).Count);
	}

	[Fact]
	public async Task FirstStartOfTwoClientsAtOnce_MakesOneDatabaseAndOneUser()
	{
		var clients = await Task.WhenAll(_folder.OpenAsync(), _folder.OpenAsync());

		await NewDeckAsync(clients[0]);

		Assert.Single(await clients[1].Decks.GetAllAsync());
		Assert.Equal(1L, Read("SELECT COUNT(*) FROM Users"));
	}

	[Fact]
	public async Task AFileOfSomethingElse_IsRefusedAndLeftAlone()
	{
		Execute(_folder.DatabasePath, "CREATE TABLE Recipes (Id INTEGER)");

		await RefusedUntouchedAsync(LocalDataError.Foreign);
	}

	[Fact]
	public async Task ADamagedFile_IsRefusedAndLeftAlone()
	{
		File.WriteAllText(_folder.DatabasePath, new string('x', 4096));

		await RefusedUntouchedAsync(LocalDataError.Damaged);
	}

	[Fact]
	public async Task ADatabaseOfANewerVersion_IsRefusedAndLeftAlone()
	{
		await _folder.OpenAsync();
		await _folder.CloseAsync();
		Execute(_folder.DatabasePath, "INSERT INTO __EFMigrationsHistory VALUES ('99990101000000_Later', '99.0')");

		await RefusedUntouchedAsync(LocalDataError.Newer);
	}

	[Fact]
	public async Task AnUpgrade_KeepsACopyOfEachVersionItLeftAndAllTheData()
	{
		var clients = await _folder.OpenAsync();
		await NewDeckAsync(clients);
		await _folder.CloseAsync();
		var versions = new SqliteSchema().Migrations.ToList();

		for (var next = 1; next <= 4; next++)
		{
			var left = versions[^1];
			versions.Add($"9999010100000{next}_Next");
			using var file = new LocalDatabaseFile(_folder.Path, new LaterSchema(versions));

			await file.PrepareAsync();

			Assert.Equal(1L, Read("SELECT COUNT(*) FROM Decks", $"{_folder.DatabasePath}.{left}.bak"));
		}

		Assert.Equal(3, Directory.GetFiles(_folder.Path, "*.bak").Length);
		Assert.Equal(1L, Read("SELECT COUNT(*) FROM Decks"));
	}

	// The real migrations over a database of the first release.
	[Fact]
	public async Task TheHistoryMigration_KeepsOldReviewsAndACopy()
	{
		await using (var old = new ServiceCollection().AddSqliteDataAccess(_folder.DatabasePath).BuildServiceProvider())
		await using (var scope = old.CreateAsyncScope())
		{
			await scope.ServiceProvider.GetRequiredService<VocabularyTrainerDbContext>().GetService<IMigrator>().MigrateAsync("Initial");
		}

		SqliteConnection.ClearAllPools();

		Execute(_folder.DatabasePath, "PRAGMA application_id = 0x56545231; PRAGMA foreign_keys = OFF; INSERT INTO TrainingReviews (UserId, ReviewId, WordId, DictionaryId, AlgorithmCode, Grade, ReviewedAt) VALUES (1, 'x', 1, 1, 'Sm2', 2, '2026-12-01')");

		using var file = new LocalDatabaseFile(_folder.Path, new SqliteSchema());
		await file.PrepareAsync();

		Assert.Equal(1L, Read("SELECT COUNT(*) FROM TrainingReviews WHERE Grade = 2 AND TargetKind IS NULL AND AnswerShown IS NULL"));
		Assert.Single(Directory.GetFiles(_folder.Path, "*.bak"));
	}

	[Fact]
	public async Task TheDeckRename_KeepsDecksWordsAndTheirHistory()
	{
		await using (var old = new ServiceCollection().AddSqliteDataAccess(_folder.DatabasePath).BuildServiceProvider())
		await using (var scope = old.CreateAsyncScope())
		{
			await scope.ServiceProvider.GetRequiredService<VocabularyTrainerDbContext>().GetService<IMigrator>().MigrateAsync("DeckTranslationLanguage");
		}

		SqliteConnection.ClearAllPools();

		Execute(_folder.DatabasePath, """
			PRAGMA application_id = 0x56545231;
			INSERT INTO Users (ID, DisplayName, CreatedAt, IsBlocked) VALUES (100, 'kept', '2026-12-01', 0);
			INSERT INTO Dictionaries (ID, UserId, Name, AlgorithmId, NewWordsPerDay, ColorRgb) SELECT 50, 100, 'kept deck', MIN(ID), 7, 5 FROM Algorithms;
			INSERT INTO Words (ID, UserId, DictionaryId, Value, NormalizedText, LanguageCode, DateAdded, DateModified) VALUES (60, 100, 50, 'kept', 'kept', 'en', '2026-12-01', '2026-12-01');
			INSERT INTO WordTranslations (WordId, Text) VALUES (60, 'saved');
			INSERT INTO TrainingReviews (UserId, ReviewId, WordId, DictionaryId, AlgorithmCode, Grade, ReviewedAt) VALUES (100, 'x', 60, 50, 'Fsrs', 2, '2026-12-01');
			""");

		using var file = new LocalDatabaseFile(_folder.Path, new SqliteSchema());
		await file.PrepareAsync();

		Assert.Equal(1L, Read("SELECT COUNT(*) FROM Decks WHERE ID = 50 AND Name = 'kept deck' AND NewWordsPerDay = 7 AND ColorRgb = 5"));
		Assert.Equal(1L, Read("SELECT COUNT(*) FROM Words w JOIN WordTranslations t ON t.WordId = w.ID WHERE w.DeckId = 50 AND t.Text = 'saved'"));
		Assert.Equal(1L, Read("SELECT COUNT(*) FROM TrainingReviews WHERE DeckId = 50"));
		Assert.Equal(0L, Read("SELECT COUNT(*) FROM pragma_foreign_key_check"));
		Assert.Equal(0L, Read("SELECT COUNT(*) FROM sqlite_master WHERE sql LIKE '%Dictionar%'"));
	}

	[Fact]
	public async Task TheListeningMigration_KeepsTheStateOfEveryAlgorithm()
	{
		var clients = await _folder.OpenAsync();
		await AddWordAsync(clients, await NewDeckAsync(clients), "kept");
		await _folder.CloseAsync();

		// Back to the previous schema, with the state a real database would hold there.
		await using (var old = new ServiceCollection().AddSqliteDataAccess(_folder.DatabasePath).BuildServiceProvider())
		await using (var scope = old.CreateAsyncScope())
		{
			await scope.ServiceProvider.GetRequiredService<VocabularyTrainerDbContext>().GetService<IMigrator>().MigrateAsync("Fsrs");
		}

		SqliteConnection.ClearAllPools();

		Execute(_folder.DatabasePath, """
			INSERT INTO WordWeightBasedParams (WordId, Weight) SELECT ID, 7 FROM Words;
			INSERT INTO WordSm2Params (WordId, Repetitions, IntervalDays, EaseFactor, Lapses) SELECT ID, 2, 6, '2.5', 0 FROM Words;
			INSERT INTO WordFsrsParams (WordId, Stability, Difficulty, Lapses) SELECT ID, 3.5, 5.0, 0 FROM Words;
			""");

		using var file = new LocalDatabaseFile(_folder.Path, new SqliteSchema());
		await file.PrepareAsync();

		Assert.Equal(1L, Read("SELECT COUNT(*) FROM WordWeightBasedParams WHERE Weight = 7 AND TargetKind = 0"));
		Assert.Equal(1L, Read("SELECT COUNT(*) FROM WordFsrsParams WHERE Stability = 3.5 AND TargetKind = 0"));
		Assert.Single(Directory.GetFiles(_folder.Path, "*.bak"));
	}

	[Fact]
	public async Task TheSm2Removal_MovesItsDecksToFsrsAndKeepsTheWords()
	{
		var clients = await _folder.OpenAsync();
		await AddWordAsync(clients, await NewDeckAsync(clients), "kept");
		await _folder.CloseAsync();

		await using (var old = new ServiceCollection().AddSqliteDataAccess(_folder.DatabasePath).BuildServiceProvider())
		await using (var scope = old.CreateAsyncScope())
		{
			await scope.ServiceProvider.GetRequiredService<VocabularyTrainerDbContext>().GetService<IMigrator>().MigrateAsync("ListeningTargets");
		}

		SqliteConnection.ClearAllPools();

		Execute(_folder.DatabasePath, """
			INSERT INTO Algorithms (Code) VALUES ('Sm2');
			UPDATE Dictionaries SET AlgorithmId = (SELECT ID FROM Algorithms WHERE Code = 'Sm2');
			INSERT INTO WordSm2Params (WordId, TargetKind, Repetitions, IntervalDays, EaseFactor, Lapses) SELECT ID, 0, 2, 6, '2.5', 0 FROM Words;
			""");

		using var file = new LocalDatabaseFile(_folder.Path, new SqliteSchema());
		await file.PrepareAsync();

		Assert.Equal(1L, Read("SELECT COUNT(*) FROM Decks d JOIN Algorithms a ON a.ID = d.AlgorithmId WHERE a.Code = 'Fsrs'"));
		Assert.Equal(0L, Read("SELECT COUNT(*) FROM Algorithms WHERE Code = 'Sm2'"));
		Assert.Equal(0L, Read("SELECT COUNT(*) FROM sqlite_master WHERE name = 'WordSm2Params'"));
		Assert.Equal(1L, Read("SELECT COUNT(*) FROM Words"));
	}

	[Fact]
	public async Task AnUpgradeWhileAnotherClientIsOpen_IsRefused()
	{
		await _folder.OpenAsync();
		using var newer = new LocalDatabaseFile(_folder.Path, new LaterSchema([.. new SqliteSchema().Migrations, "99990101000000_Next"]));

		var error = await Assert.ThrowsAsync<LocalDataException>(newer.PrepareAsync);

		Assert.Equal(LocalDataError.InUse, error.Error);
		Assert.Empty(Directory.GetFiles(_folder.Path, "*.bak"));
	}

	[Fact]
	public async Task ACopy_BringsBackWhatItHeldAndTheReplacedDataIsKept()
	{
		var host = _folder.NewHost();
		var clients = await _folder.OpenAsync(host);
		var data = host.GetRequiredService<ILocalData>();
		var deck = await NewDeckAsync(clients);
		await AddWordAsync(clients, deck, "kept");
		var copy = Path.Combine(_folder.Path, "copies", "mine.db");

		await data.BackupAsync(copy);
		await AddWordAsync(clients, deck, "added later");
		await data.RestoreAsync(copy);

		Assert.Equal("kept", Assert.Single(await clients.Words.GetAllAsync()).Value);
		Assert.Equal(2L, Read("SELECT COUNT(*) FROM Words", $"{_folder.DatabasePath}.before-restore.bak"));
		Assert.Equal(1L, Read("SELECT COUNT(*) FROM Words", copy));
	}

	[Fact]
	public async Task ACopy_CanBeRestoredIntoAnEmptyFolderAndOverADamagedDatabase()
	{
		var host = _folder.NewHost();
		var clients = await _folder.OpenAsync(host);
		await NewDeckAsync(clients);
		var copy = Path.Combine(_folder.Path, "mine.db");
		await host.GetRequiredService<ILocalData>().BackupAsync(copy);

		await using var other = new LocalFolder();
		File.WriteAllText(other.DatabasePath, new string('x', 4096));
		var damaged = other.NewHost();
		await damaged.GetRequiredService<ILocalData>().RestoreAsync(copy);

		Assert.Single(await (await other.OpenAsync(damaged)).Decks.GetAllAsync());
		Assert.Single(Directory.GetFiles(other.Path, "vocabulary.db.damaged-*"));
	}

	[Theory]
	[InlineData("CREATE TABLE Recipes (Id INTEGER)", LocalDataError.Foreign)]
	[InlineData(null, LocalDataError.Damaged)]
	public async Task RestoringAWrongFile_ChangesNothing(string? sql, LocalDataError expected)
	{
		var host = _folder.NewHost();
		var clients = await _folder.OpenAsync(host);
		await NewDeckAsync(clients);
		var wrong = Path.Combine(_folder.Path, "wrong.db");

		if (sql is null) File.WriteAllText(wrong, new string('x', 4096));
		else Execute(wrong, sql);

		var error = await Assert.ThrowsAsync<LocalDataException>(() => host.GetRequiredService<ILocalData>().RestoreAsync(wrong));

		Assert.Equal(expected, error.Error);
		Assert.Single(await clients.Decks.GetAllAsync());
		Assert.Empty(Directory.GetFiles(_folder.Path, "*.bak"));
	}

	[Fact]
	public async Task RestoringWhileAnotherClientIsOpen_IsRefused()
	{
		var host = _folder.NewHost();
		var clients = await _folder.OpenAsync(host);
		await NewDeckAsync(clients);
		var copy = Path.Combine(_folder.Path, "mine.db");
		var data = host.GetRequiredService<ILocalData>();
		await data.BackupAsync(copy);
		var other = await _folder.OpenAsync();

		var error = await Assert.ThrowsAsync<LocalDataException>(() => data.RestoreAsync(copy));

		Assert.Equal(LocalDataError.InUse, error.Error);
		Assert.Single(await clients.Decks.GetAllAsync());
		Assert.Single(await other.Decks.GetAllAsync());
	}

	public ValueTask DisposeAsync() => _folder.DisposeAsync();

	private async Task RefusedUntouchedAsync(LocalDataError expected)
	{
		var before = File.ReadAllBytes(_folder.DatabasePath);

		var error = await Assert.ThrowsAsync<LocalDataException>(() => _folder.OpenAsync());

		Assert.Equal(expected, error.Error);
		await _folder.CloseAsync();
		Assert.Equal(before, File.ReadAllBytes(_folder.DatabasePath));
	}

	private static async Task<int> NewDeckAsync(Clients clients) =>
		(await clients.Decks.AddAsync(new AddDeckRequest("Words", "en"))).Value.Id;

	private static async Task AddWordAsync(Clients clients, int deckId, string value)
	{
		var added = await clients.Words.AddAsync(new AddWordRequest(value, [new WordTranslationDto("слово")], deckId));
		Assert.True(added.Successful, added.ErrorMessage);
	}

	private object Read(string sql, string? path = null)
	{
		using var connection = Open(path ?? _folder.DatabasePath);
		using var command = connection.CreateCommand();
		command.CommandText = sql;

		return command.ExecuteScalar()!;
	}

	private static void Execute(string path, string sql)
	{
		using var connection = Open(path);
		using var command = connection.CreateCommand();
		command.CommandText = sql;
		command.ExecuteNonQuery();
	}

	private static SqliteConnection Open(string path)
	{
		var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
		connection.Open();
		// Deck names are indexed with the collation of the application.
		connection.CreateCollation("VT_TEXT", string.CompareOrdinal);

		return connection;
	}

	// The next version of the application: more migrations, and nothing to do for them.
	private sealed class LaterSchema(IEnumerable<string> migrations) : ILocalSchema
	{
		public IReadOnlyList<string> Migrations { get; } = migrations.ToList();

		public Task MigrateAsync(string path)
		{
			var rows = string.Join(", ", Migrations.Select(id => $"('{id}', 'test')"));
			Execute(path, $"INSERT OR IGNORE INTO __EFMigrationsHistory VALUES {rows}");

			return Task.CompletedTask;
		}
	}
}
