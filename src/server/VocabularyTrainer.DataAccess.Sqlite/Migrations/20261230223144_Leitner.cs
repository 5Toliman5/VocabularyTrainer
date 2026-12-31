using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VocabularyTrainer.DataAccess.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class Leitner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WordLeitnerParams",
                columns: table => new
                {
                    WordId = table.Column<int>(type: "INTEGER", nullable: false),
                    TargetKind = table.Column<int>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false),
                    NextDueAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WordLeitnerParams", x => new { x.WordId, x.TargetKind });
                    table.CheckConstraint("CK_WordLeitnerParams_Level", "Level BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_WordLeitnerParams_Words_WordId",
                        column: x => x.WordId,
                        principalTable: "Words",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WordLeitnerParams_NextDueAt",
                table: "WordLeitnerParams",
                column: "NextDueAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WordLeitnerParams");
        }
    }
}
