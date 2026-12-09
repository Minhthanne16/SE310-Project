using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoundGradeBounds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "GradingConfig_AverageMin",
                table: "ThesisRounds",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 5m);

            migrationBuilder.AddColumn<decimal>(
                name: "GradingConfig_ExcellentMin",
                table: "ThesisRounds",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 9m);

            migrationBuilder.AddColumn<decimal>(
                name: "GradingConfig_FairMin",
                table: "ThesisRounds",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 7m);

            migrationBuilder.AddColumn<decimal>(
                name: "GradingConfig_GoodMin",
                table: "ThesisRounds",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 8m);

            migrationBuilder.AddColumn<decimal>(
                name: "AverageMin",
                table: "ProgramRoundDefaults",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 5m);

            migrationBuilder.AddColumn<decimal>(
                name: "ExcellentMin",
                table: "ProgramRoundDefaults",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 9m);

            migrationBuilder.AddColumn<decimal>(
                name: "FairMin",
                table: "ProgramRoundDefaults",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 7m);

            migrationBuilder.AddColumn<decimal>(
                name: "GoodMin",
                table: "ProgramRoundDefaults",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 8m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GradingConfig_AverageMin",
                table: "ThesisRounds");

            migrationBuilder.DropColumn(
                name: "GradingConfig_ExcellentMin",
                table: "ThesisRounds");

            migrationBuilder.DropColumn(
                name: "GradingConfig_FairMin",
                table: "ThesisRounds");

            migrationBuilder.DropColumn(
                name: "GradingConfig_GoodMin",
                table: "ThesisRounds");

            migrationBuilder.DropColumn(
                name: "AverageMin",
                table: "ProgramRoundDefaults");

            migrationBuilder.DropColumn(
                name: "ExcellentMin",
                table: "ProgramRoundDefaults");

            migrationBuilder.DropColumn(
                name: "FairMin",
                table: "ProgramRoundDefaults");

            migrationBuilder.DropColumn(
                name: "GoodMin",
                table: "ProgramRoundDefaults");
        }
    }
}
