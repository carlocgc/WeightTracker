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
                name: "IX_Users_UserName",
                table: "Users",
                column: "UserName",
                unique: true);

            // Written by hand because EF's own table rebuild commits in several steps, so a power cut could leave
            // the database half upgraded and unable to start. This way the whole migration is one transaction.
            // Existing settings and weights go to the seeded first user.
            migrationBuilder.Sql("""
                CREATE TABLE "new_AppSettings" (
                    "UserId" INTEGER NOT NULL CONSTRAINT "PK_AppSettings" PRIMARY KEY,
                    "DisplayUnit" TEXT NOT NULL,
                    "GoalWeightKg" TEXT NULL,
                    "WeekStartsOn" INTEGER NOT NULL,
                    "TimeZoneId" TEXT NOT NULL,
                    "Theme" TEXT NOT NULL,
                    CONSTRAINT "FK_AppSettings_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "new_AppSettings" ("UserId", "DisplayUnit", "GoalWeightKg", "WeekStartsOn", "TimeZoneId", "Theme")
                    SELECT "Id", "DisplayUnit", "GoalWeightKg", "WeekStartsOn", "TimeZoneId", "Theme" FROM "AppSettings" WHERE "Id" = 1;
                DROP TABLE "AppSettings";
                ALTER TABLE "new_AppSettings" RENAME TO "AppSettings";

                CREATE TABLE "new_WeightEntries" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_WeightEntries" PRIMARY KEY AUTOINCREMENT,
                    "UserId" INTEGER NOT NULL,
                    "EntryDate" TEXT NOT NULL,
                    "WeightKg" TEXT NOT NULL,
                    "Note" TEXT NULL,
                    "CreatedAtUtc" TEXT NOT NULL,
                    "UpdatedAtUtc" TEXT NOT NULL,
                    CONSTRAINT "CK_WeightEntries_WeightKg_Valid" CHECK (CAST(WeightKg AS REAL) >= 0.1 AND CAST(WeightKg AS REAL) <= 1000 AND CAST(WeightKg AS REAL) = ROUND(CAST(WeightKg AS REAL), 3)),
                    CONSTRAINT "FK_WeightEntries_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "new_WeightEntries" ("Id", "UserId", "EntryDate", "WeightKg", "Note", "CreatedAtUtc", "UpdatedAtUtc")
                    SELECT "Id", 1, "EntryDate", "WeightKg", "Note", "CreatedAtUtc", "UpdatedAtUtc" FROM "WeightEntries";
                DROP TABLE "WeightEntries";
                ALTER TABLE "new_WeightEntries" RENAME TO "WeightEntries";
                CREATE UNIQUE INDEX "IX_WeightEntries_UserId_EntryDate" ON "WeightEntries" ("UserId", "EntryDate");
                """);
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
