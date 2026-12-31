using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VocabularyTrainer.DataAccess.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class DeckTranslationLanguage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TranslationLanguageCode",
                table: "Dictionaries",
                type: "TEXT",
                maxLength: 10,
                nullable: true,
                collation: "NOCASE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TranslationLanguageCode",
                table: "Dictionaries");
        }
    }
}
