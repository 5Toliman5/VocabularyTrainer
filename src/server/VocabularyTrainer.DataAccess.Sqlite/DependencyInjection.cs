using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace VocabularyTrainer.DataAccess.Sqlite
{
	public static class DependencyInjection
	{
		// The caller creates or upgrades the file with Database.Migrate() before the first use.
		public static IServiceCollection AddSqliteDataAccess(this IServiceCollection services, string databasePath)
		{
			var connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, ForeignKeys = true }.ToString();

			services.AddDbContext<VocabularyTrainerDbContext, SqliteVocabularyTrainerDbContext>(options =>
				options.UseSqlite(connectionString).AddInterceptors(SqliteConnectionSetup.Instance));
			services.AddDataAccess();

			services.AddSingleton<ISqlDialect, SqliteDialect>();
			services.AddSingleton<IPronunciationOutbox, NoPronunciationOutbox>();

			return services;
		}
	}
}
