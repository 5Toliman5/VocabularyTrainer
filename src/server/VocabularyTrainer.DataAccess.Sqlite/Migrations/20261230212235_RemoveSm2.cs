using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VocabularyTrainer.DataAccess.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSm2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Decks of the removed algorithm move to FSRS; their words start there as new.
            migrationBuilder.Sql("""
                INSERT INTO Algorithms (Code) SELECT 'Fsrs' WHERE NOT EXISTS (SELECT 1 FROM Algorithms WHERE Code = 'Fsrs');
                UPDATE Dictionaries SET AlgorithmId = (SELECT ID FROM Algorithms WHERE Code = 'Fsrs')
                    WHERE AlgorithmId IN (SELECT ID FROM Algorithms WHERE Code = 'Sm2');
                UPDATE TrainingReviews SET PreviousState = 'none' WHERE PreviousState = 'sm2';
                DELETE FROM Algorithms WHERE Code = 'Sm2';
                """);

            migrationBuilder.DropTable(
                name: "WordSm2Params");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WordSm2Params",
                columns: table => new
                {
                    WordId = table.Column<int>(type: "INTEGER", nullable: false),
                    TargetKind = table.Column<int>(type: "INTEGER", nullable: false),
                    EaseFactor = table.Column<decimal>(type: "TEXT", nullable: false, defaultValue: 2.50m),
                    IntervalDays = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    Lapses = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    LastReviewedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NextDueAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Repetitions = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WordSm2Params", x => new { x.WordId, x.TargetKind });
                    table.ForeignKey(
                        name: "FK_WordSm2Params_Words_WordId",
                        column: x => x.WordId,
                        principalTable: "Words",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WordSm2Params_NextDueAt",
                table: "WordSm2Params",
                column: "NextDueAt");
        }
    }
}
