using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddScoreSheets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScoreSheets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TopicId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    GraderId = table.Column<Guid>(type: "uuid", nullable: false),
                    EnteredById = table.Column<Guid>(type: "uuid", nullable: false),
                    CouncilId = table.Column<Guid>(type: "uuid", nullable: true),
                    TemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Total = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    MaxScore = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Score = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScoreSheets", x => x.Id);
                    table.CheckConstraint("CK_ScoreSheets_Council", "(\"Role\" IN ('Chair', 'Secretary')) = (\"CouncilId\" IS NOT NULL)");
                    table.CheckConstraint("CK_ScoreSheets_Score", "CAST(\"Score\" AS REAL) >= 0 AND CAST(\"Score\" AS REAL) <= 10");
                    table.CheckConstraint("CK_ScoreSheets_Total", "CAST(\"Total\" AS REAL) >= 0 AND CAST(\"Total\" AS REAL) <= CAST(\"MaxScore\" AS REAL)");
                    table.ForeignKey(
                        name: "FK_ScoreSheets_DefenseCouncils_CouncilId",
                        column: x => x.CouncilId,
                        principalTable: "DefenseCouncils",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScoreSheets_EvaluationTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "EvaluationTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScoreSheets_ThesisTopics_TopicId",
                        column: x => x.TopicId,
                        principalTable: "ThesisTopics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScoreSheets_Users_EnteredById",
                        column: x => x.EnteredById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScoreSheets_Users_GraderId",
                        column: x => x.GraderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScoreSheets_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScoreSheetItems",
                columns: table => new
                {
                    SheetId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubCriterionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScoreSheetItems", x => new { x.SheetId, x.SubCriterionId });
                    table.CheckConstraint("CK_ScoreSheetItems_Score", "CAST(\"Score\" AS REAL) >= 0");
                    table.ForeignKey(
                        name: "FK_ScoreSheetItems_EvaluationSubCriteria_SubCriterionId",
                        column: x => x.SubCriterionId,
                        principalTable: "EvaluationSubCriteria",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScoreSheetItems_ScoreSheets_SheetId",
                        column: x => x.SheetId,
                        principalTable: "ScoreSheets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScoreSheetLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SheetId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PreviousScore = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: true),
                    NewScore = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    Detail = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScoreSheetLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScoreSheetLogs_ScoreSheets_SheetId",
                        column: x => x.SheetId,
                        principalTable: "ScoreSheets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScoreSheetLogs_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScoreSheetItems_SubCriterionId",
                table: "ScoreSheetItems",
                column: "SubCriterionId");

            migrationBuilder.CreateIndex(
                name: "IX_ScoreSheetLogs_ActorUserId",
                table: "ScoreSheetLogs",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ScoreSheetLogs_SheetId_CreatedAt",
                table: "ScoreSheetLogs",
                columns: new[] { "SheetId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ScoreSheets_CouncilId",
                table: "ScoreSheets",
                column: "CouncilId");

            migrationBuilder.CreateIndex(
                name: "IX_ScoreSheets_EnteredById",
                table: "ScoreSheets",
                column: "EnteredById");

            migrationBuilder.CreateIndex(
                name: "IX_ScoreSheets_GraderId",
                table: "ScoreSheets",
                column: "GraderId");

            migrationBuilder.CreateIndex(
                name: "IX_ScoreSheets_StudentId",
                table: "ScoreSheets",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_ScoreSheets_TemplateId",
                table: "ScoreSheets",
                column: "TemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_ScoreSheets_TopicId_StudentId_Role",
                table: "ScoreSheets",
                columns: new[] { "TopicId", "StudentId", "Role" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScoreSheetItems");

            migrationBuilder.DropTable(
                name: "ScoreSheetLogs");

            migrationBuilder.DropTable(
                name: "ScoreSheets");
        }
    }
}
