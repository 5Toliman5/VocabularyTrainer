using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VocabularyTrainer.DataAccess.Sqlite.Migrations
{
	// Written by hand: the scaffolded migration dropped the table of decks and created an empty one.
	/// <inheritdoc />
	public partial class RenameDictionariesToDecks : Migration
	{
		/// <inheritdoc />
		protected override void Up(MigrationBuilder migrationBuilder) =>
			Rename(migrationBuilder, "Dictionaries", "Decks", "DictionaryId", "DeckId");

		/// <inheritdoc />
		protected override void Down(MigrationBuilder migrationBuilder) =>
			Rename(migrationBuilder, "Decks", "Dictionaries", "DeckId", "DictionaryId");

		private static void Rename(MigrationBuilder migration, string from, string to, string fromColumn, string toColumn)
		{
			// Constraints cannot be renamed in SQLite; dropping and adding them makes EF Core rebuild the tables with their rows.
			migration.DropForeignKey($"FK_Words_{from}_{fromColumn}", "Words");

			migration.RenameTable(name: from, newName: to);
			migration.RenameColumn(name: fromColumn, table: "Words", newName: toColumn);
			migration.RenameColumn(name: fromColumn, table: "TrainingReviews", newName: toColumn);
			migration.RenameIndex($"IX_Words_{fromColumn}", table: "Words", newName: $"IX_Words_{toColumn}");
			migration.RenameIndex($"IX_{from}_AlgorithmId", table: to, newName: $"IX_{to}_AlgorithmId");
			migration.RenameIndex($"UQ_{from}_UserId_Name", table: to, newName: $"UQ_{to}_UserId_Name");

			migration.DropPrimaryKey($"PK_{from}", to);
			migration.AddPrimaryKey($"PK_{to}", to, "ID");

			foreach (var (column, condition) in new[]
			{
				("CardBack", "CardBack IS NULL OR CardBack >= 0"),
				("ColorRgb", "ColorRgb IS NULL OR ColorRgb BETWEEN 0 AND 16777215"),
				("NewWordsPerDay", "NewWordsPerDay BETWEEN 0 AND 1000"),
			})
			{
				migration.DropCheckConstraint($"CK_{from}_{column}", to);
				migration.AddCheckConstraint($"CK_{to}_{column}", to, condition);
			}

			foreach (var (principal, column) in new[] { ("Algorithms", "AlgorithmId"), ("Users", "UserId") })
			{
				migration.DropForeignKey($"FK_{from}_{principal}_{column}", to);
				migration.AddForeignKey($"FK_{to}_{principal}_{column}", to, column, principal,
					principalColumn: "ID", onDelete: ReferentialAction.Restrict);
			}

			migration.AddForeignKey($"FK_Words_{to}_{toColumn}", "Words", toColumn, to,
				principalColumn: "ID", onDelete: ReferentialAction.Cascade);
		}
	}
}
