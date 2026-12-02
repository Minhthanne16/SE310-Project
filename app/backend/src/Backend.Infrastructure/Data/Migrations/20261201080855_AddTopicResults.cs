using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTopicResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ResultConfirmedAt",
                table: "ThesisTopics",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ResultConfirmedById",
                table: "ThesisTopics",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResultPublishedAt",
                table: "ThesisTopics",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ResultPublishedById",
                table: "ThesisTopics",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ResultConfirmedAt",
                table: "ThesisTopics");

            migrationBuilder.DropColumn(
                name: "ResultConfirmedById",
                table: "ThesisTopics");

            migrationBuilder.DropColumn(
                name: "ResultPublishedAt",
                table: "ThesisTopics");

            migrationBuilder.DropColumn(
                name: "ResultPublishedById",
                table: "ThesisTopics");
        }
    }
}
