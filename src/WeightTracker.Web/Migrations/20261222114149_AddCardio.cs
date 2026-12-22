using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WeightTracker.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCardio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Calories",
                table: "WorkoutSet",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DistanceKm",
                table: "WorkoutSet",
                type: "TEXT",
                precision: 7,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Minutes",
                table: "WorkoutSet",
                type: "TEXT",
                precision: 6,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Calories",
                table: "WorkoutSet");

            migrationBuilder.DropColumn(
                name: "DistanceKm",
                table: "WorkoutSet");

            migrationBuilder.DropColumn(
                name: "Minutes",
                table: "WorkoutSet");
        }
    }
}
