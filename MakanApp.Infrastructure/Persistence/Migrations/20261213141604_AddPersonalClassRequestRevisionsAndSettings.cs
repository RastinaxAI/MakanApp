using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakanApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalClassRequestRevisionsAndSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LatestSubmittedRevisionNumber",
                schema: "academic",
                table: "PersonalClassRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "academic",
                table: "PersonalClasses",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                schema: "academic",
                table: "PersonalClasses",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rules",
                schema: "academic",
                table: "PersonalClassRequests",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rules",
                schema: "academic",
                table: "PersonalClasses",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SettingsUpdatedAtUtc",
                schema: "academic",
                table: "PersonalClasses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PersonalClassRequestRevisions",
                schema: "academic",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionNumber = table.Column<int>(type: "int", nullable: false),
                    SubmittedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Rules = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    SuggestedCapacity = table.Column<int>(type: "int", nullable: false),
                    SuggestedManagerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SuggestedTeacherUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalClassRequestRevisions", x => new { x.RequestId, x.RevisionNumber });
                    table.CheckConstraint("CK_PersonalClassRequestRevisions_Capacity", "[SuggestedCapacity] > 0");
                    table.CheckConstraint("CK_PersonalClassRequestRevisions_Number", "[RevisionNumber] > 0");
                    table.ForeignKey(
                        name: "FK_PersonalClassRequestRevisions_PersonalClassRequests_RequestId",
                        column: x => x.RequestId,
                        principalSchema: "academic",
                        principalTable: "PersonalClassRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalClassRequestRevisions_Users_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalClassRequestRevisions_Users_SuggestedManagerUserId",
                        column: x => x.SuggestedManagerUserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalClassRequestRevisions_Users_SuggestedTeacherUserId",
                        column: x => x.SuggestedTeacherUserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PersonalClassRequestRevisionEvents",
                schema: "academic",
                columns: table => new
                {
                    AuditId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionNumber = table.Column<int>(type: "int", nullable: false),
                    InputVersion = table.Column<byte[]>(type: "binary(8)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalClassRequestRevisionEvents", x => x.AuditId);
                    table.ForeignKey(
                        name: "FK_PersonalClassRequestRevisionEvents_AdminAuditLogs_AuditId",
                        column: x => x.AuditId,
                        principalSchema: "platform",
                        principalTable: "AdminAuditLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonalClassRequestRevisionEvents_PersonalClassRequestRevisions_RequestId_RevisionNumber",
                        columns: x => new { x.RequestId, x.RevisionNumber },
                        principalSchema: "academic",
                        principalTable: "PersonalClassRequestRevisions",
                        principalColumns: new[] { "RequestId", "RevisionNumber" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PersonalClassRequestRevisionEvents_RequestId_RevisionNumber_InputVersion",
                schema: "academic",
                table: "PersonalClassRequestRevisionEvents",
                columns: new[] { "RequestId", "RevisionNumber", "InputVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonalClassRequestRevisions_SubmittedByUserId",
                schema: "academic",
                table: "PersonalClassRequestRevisions",
                column: "SubmittedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalClassRequestRevisions_SuggestedManagerUserId",
                schema: "academic",
                table: "PersonalClassRequestRevisions",
                column: "SuggestedManagerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalClassRequestRevisions_SuggestedTeacherUserId",
                schema: "academic",
                table: "PersonalClassRequestRevisions",
                column: "SuggestedTeacherUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PersonalClassRequestRevisionEvents",
                schema: "academic");

            migrationBuilder.DropTable(
                name: "PersonalClassRequestRevisions",
                schema: "academic");

            migrationBuilder.DropColumn(
                name: "LatestSubmittedRevisionNumber",
                schema: "academic",
                table: "PersonalClassRequests");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "academic",
                table: "PersonalClasses");

            migrationBuilder.DropColumn(
                name: "Purpose",
                schema: "academic",
                table: "PersonalClasses");

            migrationBuilder.DropColumn(
                name: "Rules",
                schema: "academic",
                table: "PersonalClassRequests");

            migrationBuilder.DropColumn(
                name: "Rules",
                schema: "academic",
                table: "PersonalClasses");

            migrationBuilder.DropColumn(
                name: "SettingsUpdatedAtUtc",
                schema: "academic",
                table: "PersonalClasses");
        }
    }
}
