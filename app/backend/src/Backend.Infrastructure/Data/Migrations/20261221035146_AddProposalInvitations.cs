using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProposalInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProposalInvitations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TopicId = table.Column<Guid>(type: "uuid", nullable: false),
                    LecturerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    RespondedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProposalInvitations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProposalInvitations_ThesisTopics_TopicId",
                        column: x => x.TopicId,
                        principalTable: "ThesisTopics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProposalInvitations_Users_LecturerId",
                        column: x => x.LecturerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProposalInvitations_LecturerId_Status",
                table: "ProposalInvitations",
                columns: new[] { "LecturerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ProposalInvitations_TopicId_LecturerId",
                table: "ProposalInvitations",
                columns: new[] { "TopicId", "LecturerId" },
                unique: true);

            // Đề xuất cũ có đúng một GV: tạo một lời mời theo trạng thái hiện tại của đề xuất (PDR-092).
            migrationBuilder.Sql("""
                INSERT INTO "ProposalInvitations" ("Id", "TopicId", "LecturerId", "Status", "RespondedAt", "CreatedAt")
                SELECT gen_random_uuid(), t."Id", t."SupervisorId",
                       CASE t."Status" WHEN 'PendingApproval' THEN 'Pending' WHEN 'Rejected' THEN 'Rejected'
                                       WHEN 'Cancelled' THEN 'Cancelled' ELSE 'Accepted' END,
                       CASE WHEN t."Status" = 'PendingApproval' THEN NULL ELSE t."UpdatedAt" END,
                       t."CreatedAt"
                FROM "ThesisTopics" t
                WHERE t."Source" = 'StudentProposal';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProposalInvitations");
        }
    }
}
