using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VocabularyTrainer.DataAccess.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class ReviewHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AnswerShown",
                table: "TrainingReviews",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ContentDate",
                table: "TrainingReviews",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GradeSource",
                table: "TrainingReviews",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetKind",
                table: "TrainingReviews",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnswerShown",
                table: "TrainingReviews");

            migrationBuilder.DropColumn(
                name: "ContentDate",
                table: "TrainingReviews");

            migrationBuilder.DropColumn(
                name: "GradeSource",
                table: "TrainingReviews");

            migrationBuilder.DropColumn(
                name: "TargetKind",
                table: "TrainingReviews");
        }
    }
}
