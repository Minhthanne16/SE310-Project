using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDefenseSlotPublishStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PublishedAt",
                table: "DefenseSlots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PublishedById",
                table: "DefenseSlots",
                type: "uuid",
                nullable: true);

            // Dữ liệu đã công bố trước khi tách trạng thái từng lượt: giữ nguyên trạng thái đã công bố cho lượt cũ.
            migrationBuilder.Sql("""
                UPDATE "DefenseSlots" AS s
                SET "PublishedAt" = COALESCE(c."PublishedAt", c."CreatedAt"),
                    "PublishedById" = c."PublishedById"
                FROM "DefenseCouncils" AS c
                WHERE s."CouncilId" = c."Id"
                  AND c."Status" = 'Published'
                  AND s."Status" = 'Active';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PublishedAt",
                table: "DefenseSlots");

            migrationBuilder.DropColumn(
                name: "PublishedById",
                table: "DefenseSlots");
        }
    }
}
