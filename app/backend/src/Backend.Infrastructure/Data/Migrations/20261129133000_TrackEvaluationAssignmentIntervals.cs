using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Infrastructure.Data.Migrations;

public partial class TrackEvaluationAssignmentIntervals : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "EndedAt",
            table: "EvaluationTemplateAssignmentHistory",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsLegacyUncertain",
            table: "EvaluationTemplateAssignmentHistory",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        // Old append-only events cannot establish when an assignment ended.
        // Only the latest event matching a current assignment represents an open interval.
        migrationBuilder.Sql("""
            UPDATE "EvaluationTemplateAssignmentHistory" SET "IsLegacyUncertain" = TRUE;
            UPDATE "EvaluationTemplateAssignmentHistory" h
            SET "IsLegacyUncertain" = FALSE
            FROM "EvaluationTemplateAssignments" a
            WHERE h."Id" = (
                SELECT candidate."Id"
                FROM "EvaluationTemplateAssignmentHistory" candidate
                WHERE candidate."RoundId" = a."RoundId"
                    AND candidate."Role" = a."Role"
                    AND candidate."TemplateId" = a."TemplateId"
                ORDER BY candidate."CreatedAt" DESC, candidate."Id" DESC
                LIMIT 1
            );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EndedAt",
            table: "EvaluationTemplateAssignmentHistory");

        migrationBuilder.DropColumn(
            name: "IsLegacyUncertain",
            table: "EvaluationTemplateAssignmentHistory");
    }
}
