using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AppEng.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLanguageTools : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LookupCache",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Value = table.Column<string>(type: "jsonb", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LookupCache", x => x.Key);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LookupCache_ExpiresAt",
                table: "LookupCache",
                column: "ExpiresAt");

            // Cấp quyền dùng tra từ / dịch / ngữ pháp / bài tập cho các role sẵn có (môi trường không chạy seed).
            migrationBuilder.Sql("""
                INSERT INTO "AspNetRoleClaims" ("RoleId", "ClaimType", "ClaimValue")
                SELECT r."Id", 'permission', 'Language.Use'
                FROM "AspNetRoles" r
                WHERE r."Name" IN ('Learner', 'ContentEditor')
                  AND NOT EXISTS (
                      SELECT 1 FROM "AspNetRoleClaims" c
                      WHERE c."RoleId" = r."Id" AND c."ClaimType" = 'permission' AND c."ClaimValue" = 'Language.Use');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "AspNetRoleClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" = 'Language.Use';""");

            migrationBuilder.DropTable(
                name: "LookupCache");
        }
    }
}
