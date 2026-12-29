using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VocabularyTrainer.DataAccess.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class ListeningTargets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_WordWeightBasedParams",
                table: "WordWeightBasedParams");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WordSm2Params",
                table: "WordSm2Params");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WordFsrsParams",
                table: "WordFsrsParams");

            migrationBuilder.AddColumn<int>(
                name: "TargetKind",
                table: "WordWeightBasedParams",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TargetKind",
                table: "WordSm2Params",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TargetKind",
                table: "WordFsrsParams",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddPrimaryKey(
                name: "PK_WordWeightBasedParams",
                table: "WordWeightBasedParams",
                columns: new[] { "WordId", "TargetKind" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_WordSm2Params",
                table: "WordSm2Params",
                columns: new[] { "WordId", "TargetKind" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_WordFsrsParams",
                table: "WordFsrsParams",
                columns: new[] { "WordId", "TargetKind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_WordWeightBasedParams",
                table: "WordWeightBasedParams");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WordSm2Params",
                table: "WordSm2Params");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WordFsrsParams",
                table: "WordFsrsParams");

            migrationBuilder.DropColumn(
                name: "TargetKind",
                table: "WordWeightBasedParams");

            migrationBuilder.DropColumn(
                name: "TargetKind",
                table: "WordSm2Params");

            migrationBuilder.DropColumn(
                name: "TargetKind",
                table: "WordFsrsParams");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WordWeightBasedParams",
                table: "WordWeightBasedParams",
                column: "WordId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WordSm2Params",
                table: "WordSm2Params",
                column: "WordId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WordFsrsParams",
                table: "WordFsrsParams",
                column: "WordId");
        }
    }
}
