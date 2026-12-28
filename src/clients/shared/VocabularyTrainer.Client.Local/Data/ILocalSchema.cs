using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VocabularyTrainer.DataAccess;
using VocabularyTrainer.DataAccess.Sqlite;

namespace VocabularyTrainer.Client.Local.Data
{
	// The schema this version of the application knows.
	internal interface ILocalSchema
	{
		// Ids of the migrations, oldest first.
		IReadOnlyList<string> Migrations { get; }

		Task MigrateAsync(string path);
	}

	internal sealed class SqliteSchema : ILocalSchema
	{
		private IReadOnlyList<string>? _migrations;

		public IReadOnlyList<string> Migrations => _migrations ??= ReadMigrations();

		public async Task MigrateAsync(string path)
		{
			await using var services = Services(path);
			await using var scope = services.CreateAsyncScope();
			var database = scope.ServiceProvider.GetRequiredService<VocabularyTrainerDbContext>().Database;

			await database.MigrateAsync();
			// An index built with an older collation of .NET may be out of order.
			await database.ExecuteSqlRawAsync("REINDEX");
		}

		// The list is in the assembly; no file is opened for it.
		private static List<string> ReadMigrations()
		{
			using var services = Services(":memory:");
			using var scope = services.CreateScope();

			return scope.ServiceProvider.GetRequiredService<VocabularyTrainerDbContext>().Database.GetMigrations().ToList();
		}

		private static ServiceProvider Services(string path) =>
			new ServiceCollection().AddSqliteDataAccess(path).BuildServiceProvider();
	}
}
