using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WeightTracker.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicRoutines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPublic",
                table: "Routines",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsPublic",
                table: "Routines");
        }
    }
}
