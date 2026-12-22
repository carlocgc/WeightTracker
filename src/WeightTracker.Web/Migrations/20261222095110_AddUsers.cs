using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WeightTracker.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WeightEntries_EntryDate",
                table: "WeightEntries");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "AppSettings",
                newName: "UserId");

            migrationBuilder.AddColumn<int>(
                name: "UserId",
                table: "WeightEntries",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1); // Existing weights belong to the seeded first user.

            migrationBuilder.AlterColumn<int>(
                name: "UserId",
                table: "AppSettings",
                type: "INTEGER",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "INTEGER")
                .OldAnnotation("Sqlite:Autoincrement", true);

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false, collation: "NOCASE"),
                    PasswordHash = table.Column<string>(type: "TEXT", nullable: false),
                    SecurityStamp = table.Column<string>(type: "TEXT", nullable: false),
                    IsAdmin = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "Id", "CreatedAtUtc", "IsAdmin", "PasswordHash", "SecurityStamp", "UserName" },
                values: new object[] { 1, new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), true, "", "", "admin" });

            migrationBuilder.CreateIndex(
                name: "IX_WeightEntries_UserId_EntryDate",
                table: "WeightEntries",
                columns: new[] { "UserId", "EntryDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_UserName",
                table: "Users",
                column: "UserName",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AppSettings_Users_UserId",
                table: "AppSettings",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WeightEntries_Users_UserId",
                table: "WeightEntries",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AppSettings_Users_UserId",
                table: "AppSettings");

            migrationBuilder.DropForeignKey(
                name: "FK_WeightEntries_Users_UserId",
                table: "WeightEntries");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropIndex(
                name: "IX_WeightEntries_UserId_EntryDate",
                table: "WeightEntries");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "WeightEntries");

            migrationBuilder.RenameColumn(
                name: "UserId",
                table: "AppSettings",
                newName: "Id");

            migrationBuilder.AlterColumn<int>(
                name: "Id",
                table: "AppSettings",
                type: "INTEGER",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "INTEGER")
                .Annotation("Sqlite:Autoincrement", true);

            migrationBuilder.CreateIndex(
                name: "IX_WeightEntries_EntryDate",
                table: "WeightEntries",
                column: "EntryDate",
                unique: true);
        }
    }
}
