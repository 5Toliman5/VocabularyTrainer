using Microsoft.EntityFrameworkCore;
using VocabularyTrainer.DataAccess;

namespace VocabularyTrainer.LocalTests;

public class SchemaTests
{
	// Fails when the shared model changed and no SQLite migration was added.
	[Fact]
	public async Task Migrations_MatchTheModel()
	{
		await using var database = await LocalDatabase.CreateAsync();

		var pending = await database.Run<VocabularyTrainerDbContext, bool>(context =>
			Task.FromResult(context.Database.HasPendingModelChanges()));

		Assert.False(pending, "Add a migration: dotnet dotnet-ef migrations add <Name> --project src/server/VocabularyTrainer.DataAccess.Sqlite");
	}

	// Two clients may have the file open at once.
	[Fact]
	public async Task NewDatabase_UsesWriteAheadLog()
	{
		await using var database = await LocalDatabase.CreateAsync();

		var mode = await database.Run<VocabularyTrainerDbContext, string>(context =>
			context.Database.SqlQueryRaw<string>("SELECT journal_mode AS Value FROM pragma_journal_mode").AsAsyncEnumerable().FirstAsync().AsTask());

		Assert.Equal("wal", mode);
	}
}
