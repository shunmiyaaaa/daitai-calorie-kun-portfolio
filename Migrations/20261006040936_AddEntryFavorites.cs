using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Calory.Migrations
{
    /// <inheritdoc />
    public partial class AddEntryFavorites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsFavorite",
                table: "MealEntries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsFavorite",
                table: "ExerciseEntries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_MealEntries_UserId_IsFavorite",
                table: "MealEntries",
                columns: new[] { "UserId", "IsFavorite" });

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseEntries_UserId_IsFavorite",
                table: "ExerciseEntries",
                columns: new[] { "UserId", "IsFavorite" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MealEntries_UserId_IsFavorite",
                table: "MealEntries");

            migrationBuilder.DropIndex(
                name: "IX_ExerciseEntries_UserId_IsFavorite",
                table: "ExerciseEntries");

            migrationBuilder.DropColumn(
                name: "IsFavorite",
                table: "MealEntries");

            migrationBuilder.DropColumn(
                name: "IsFavorite",
                table: "ExerciseEntries");
        }
    }
}
