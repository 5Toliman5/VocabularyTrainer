using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace VocabularyTrainer.DataAccess.Sqlite
{
	// Dates come from the application: a default of the database would be read back with less precision
	// than the check for a stale edit compares.
	internal sealed class UtcNowGenerator : ValueGenerator<DateTime>
	{
		public override bool GeneratesTemporaryValues => false;

		public override DateTime Next(EntityEntry entry) => DateTime.UtcNow;
	}
}
