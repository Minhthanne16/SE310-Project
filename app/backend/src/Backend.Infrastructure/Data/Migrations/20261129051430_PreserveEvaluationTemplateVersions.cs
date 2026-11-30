using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PreserveEvaluationTemplateVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsVersionLocked",
                table: "EvaluationTemplates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceTemplateId",
                table: "EvaluationTemplates",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EvaluationTemplateAssignmentHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoundId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationTemplateAssignmentHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EvaluationTemplateAssignmentHistory_EvaluationTemplates_Tem~",
                        column: x => x.TemplateId,
                        principalTable: "EvaluationTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationTemplates_SourceTemplateId",
                table: "EvaluationTemplates",
                column: "SourceTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationTemplateAssignmentHistory_TemplateId",
                table: "EvaluationTemplateAssignmentHistory",
                column: "TemplateId");

            migrationBuilder.AddForeignKey(
                name: "FK_EvaluationTemplates_EvaluationTemplates_SourceTemplateId",
                table: "EvaluationTemplates",
                column: "SourceTemplateId",
                principalTable: "EvaluationTemplates",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Older versions could be unassigned and returned to Draft. Their missing history cannot be reconstructed.
            migrationBuilder.Sql("""
                UPDATE "EvaluationTemplates" SET "IsVersionLocked" = TRUE;
                INSERT INTO "EvaluationTemplateAssignmentHistory" ("Id", "TemplateId", "RoundId", "Role", "CreatedAt", "UpdatedAt")
                SELECT "Id", "TemplateId", "RoundId", "Role", COALESCE("UpdatedAt", "CreatedAt"), NULL
                FROM "EvaluationTemplateAssignments";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EvaluationTemplates_EvaluationTemplates_SourceTemplateId",
                table: "EvaluationTemplates");

            migrationBuilder.DropTable(
                name: "EvaluationTemplateAssignmentHistory");

            migrationBuilder.DropIndex(
                name: "IX_EvaluationTemplates_SourceTemplateId",
                table: "EvaluationTemplates");

            migrationBuilder.DropColumn(
                name: "IsVersionLocked",
                table: "EvaluationTemplates");

            migrationBuilder.DropColumn(
                name: "SourceTemplateId",
                table: "EvaluationTemplates");
        }
    }
}
