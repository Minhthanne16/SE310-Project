using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AllowNewTopicAfterRejectedProposal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ThesisTopics_ActiveGroupId",
                table: "ThesisTopics");

            migrationBuilder.CreateIndex(
                name: "IX_ThesisTopics_ActiveGroupId",
                table: "ThesisTopics",
                column: "GroupId",
                unique: true,
                filter: "\"GroupId\" IS NOT NULL AND \"Status\" IN ('PendingApproval', 'Registered')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ThesisTopics_ActiveGroupId",
                table: "ThesisTopics");

            migrationBuilder.CreateIndex(
                name: "IX_ThesisTopics_ActiveGroupId",
                table: "ThesisTopics",
                column: "GroupId",
                unique: true,
                filter: "\"GroupId\" IS NOT NULL AND \"Status\" IN ('PendingApproval', 'Registered', 'Rejected')");
        }
    }
}
