using Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using VocabularyTrainer.Domain.Entities;

namespace VocabularyTrainer.DataAccess.Sqlite
{
	// The shared model plus what SQLite needs. Migrations in this project are generated from it.
	public sealed class SqliteVocabularyTrainerDbContext(DbContextOptions<SqliteVocabularyTrainerDbContext> options)
		: VocabularyTrainerDbContext(options)
	{
		// Codes are ASCII, so the built-in collation is enough for them.
		private const string AsciiIgnoreCase = "NOCASE";

		private static readonly ValueConverter<DateTime, DateTime> Utc =
			new(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			base.OnModelCreating(modelBuilder);

			modelBuilder.HasDbFunction(typeof(SqliteText).GetMethod(nameof(SqliteText.Contains))!)
				.HasName(SqliteText.ContainsFunction);

			modelBuilder.Entity<UserDictionary>(builder =>
			{
				builder.Property(d => d.Name).UseCollation(SqliteText.Collation);
				builder.Property(d => d.LanguageCode).UseCollation(AsciiIgnoreCase);
				builder.Property(d => d.TranslationLanguageCode).UseCollation(AsciiIgnoreCase);
				builder.ToTable(table =>
				{
					table.HasCheckConstraint("CK_Dictionaries_CardBack", "CardBack IS NULL OR CardBack >= 0");
					table.HasCheckConstraint("CK_Dictionaries_NewWordsPerDay",
						$"NewWordsPerDay BETWEEN 0 AND {ValidationLimits.MaxNewWordsPerDay}");
					table.HasCheckConstraint("CK_Dictionaries_ColorRgb", "ColorRgb IS NULL OR ColorRgb BETWEEN 0 AND 16777215");
				});
			});

			modelBuilder.Entity<WordLeitnerParams>().ToTable(table =>
				table.HasCheckConstraint("CK_WordLeitnerParams_Level", "Level BETWEEN 1 AND 5"));

			modelBuilder.Entity<UserReminderSettings>().ToTable(table =>
			{
				table.HasCheckConstraint("CK_ReminderSettings_Minutes", "Minutes BETWEEN 0 AND 1439");
				table.HasCheckConstraint("CK_ReminderSettings_Days", "Days BETWEEN 0 AND 127");
			});

			modelBuilder.Entity<Word>(builder =>
			{
				builder.Property(w => w.Value).UseCollation(SqliteText.Collation);
				builder.Property(w => w.NormalizedText).UseCollation(SqliteText.Collation);
				builder.Property(w => w.LanguageCode).UseCollation(AsciiIgnoreCase);
				builder.Property(w => w.DateAdded).HasDefaultValueSql(null).ValueGeneratedOnAdd().HasValueGenerator<UtcNowGenerator>();
				builder.Property(w => w.DateModified).HasDefaultValueSql(null).ValueGeneratedOnAdd().HasValueGenerator<UtcNowGenerator>();
			});

			modelBuilder.Entity<WordTranslation>().Property(t => t.Text).UseCollation(SqliteText.Collation);

			// SQLite keeps no time zone, and everything stored is UTC.
			var dates = modelBuilder.Model.GetEntityTypes()
				.SelectMany(type => type.GetProperties())
				.Where(property => property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?));

			foreach (var property in dates)
			{
				property.SetValueConverter(Utc);
			}
		}
	}
}
