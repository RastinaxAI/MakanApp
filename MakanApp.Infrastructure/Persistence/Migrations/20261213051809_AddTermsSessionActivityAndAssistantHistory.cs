using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakanApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTermsSessionActivityAndAssistantHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAtUtc",
                schema: "intelligence",
                table: "AiConversations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                schema: "intelligence",
                table: "AiConversations",
                type: "nvarchar(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AiResponseFeedback",
                schema: "intelligence",
                columns: table => new
                {
                    ResponseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rating = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RemovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiResponseFeedback", x => x.ResponseId);
                    table.CheckConstraint("CK_AiResponseFeedback_Rating", "[Rating] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_AiResponseFeedback_AiConversationTurns_ResponseId",
                        column: x => x.ResponseId,
                        principalSchema: "intelligence",
                        principalTable: "AiConversationTurns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SessionActivities",
                schema: "identity",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LastActivityAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionActivities", x => x.SessionId);
                    table.ForeignKey(
                        name: "FK_SessionActivities_UserSessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "identity",
                        principalTable: "UserSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TermsReleases",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TermsVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PrivacyVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    TermsText = table.Column<string>(type: "nvarchar(max)", maxLength: 100000, nullable: false),
                    PrivacyText = table.Column<string>(type: "nvarchar(max)", maxLength: 100000, nullable: false),
                    EffectiveAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TermsReleases", x => x.Id);
                    table.CheckConstraint("CK_TermsReleases_Published", "[PublishedAtUtc] IS NULL OR [PublishedAtUtc] >= [CreatedAtUtc]");
                });

            migrationBuilder.CreateTable(
                name: "TermsAcceptances",
                schema: "identity",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReleaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcceptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TermsAcceptances", x => new { x.UserId, x.ReleaseId });
                    table.ForeignKey(
                        name: "FK_TermsAcceptances_TermsReleases_ReleaseId",
                        column: x => x.ReleaseId,
                        principalSchema: "identity",
                        principalTable: "TermsReleases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TermsAcceptances_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TermsAcceptances_ReleaseId",
                schema: "identity",
                table: "TermsAcceptances",
                column: "ReleaseId");

            migrationBuilder.CreateIndex(
                name: "IX_TermsReleases_EffectiveAtUtc",
                schema: "identity",
                table: "TermsReleases",
                column: "EffectiveAtUtc",
                unique: true,
                filter: "[PublishedAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TermsReleases_TermsVersion_PrivacyVersion",
                schema: "identity",
                table: "TermsReleases",
                columns: new[] { "TermsVersion", "PrivacyVersion" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiResponseFeedback",
                schema: "intelligence");

            migrationBuilder.DropTable(
                name: "SessionActivities",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "TermsAcceptances",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "TermsReleases",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "DeletedAtUtc",
                schema: "intelligence",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "Title",
                schema: "intelligence",
                table: "AiConversations");
        }
    }
}
