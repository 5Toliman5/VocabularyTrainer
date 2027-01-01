using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace VocabularyTrainer.DataAccess.Sqlite
{
	// Only for `dotnet ef migrations`; no database is opened by it.
	internal sealed class DesignTimeContextFactory : IDesignTimeDbContextFactory<SqliteVocabularyTrainerDbContext>
	{
		public SqliteVocabularyTrainerDbContext CreateDbContext(string[] args) =>
			new(new DbContextOptionsBuilder<SqliteVocabularyTrainerDbContext>().UseSqlite("Data Source=design.db").Options);
	}
}
