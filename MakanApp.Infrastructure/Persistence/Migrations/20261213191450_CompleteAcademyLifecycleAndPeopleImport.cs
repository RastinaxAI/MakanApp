using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakanApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompleteAcademyLifecycleAndPeopleImport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhysicalLocation",
                schema: "academic",
                table: "Sessions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Address",
                schema: "organization",
                table: "Organizations",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                schema: "organization",
                table: "Organizations",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "organization",
                table: "Organizations",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rules",
                schema: "organization",
                table: "Organizations",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SettingsUpdatedAtUtc",
                schema: "organization",
                table: "Organizations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ImportedRoleIntent",
                schema: "organization",
                table: "OrganizationPersons",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "academic",
                table: "Courses",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "academic",
                table: "AcademicPeriods",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SchoolPeopleImportReceipts",
                schema: "organization",
                columns: table => new
                {
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientOperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchoolPeopleImportReceipts", x => new { x.OrganizationId, x.ActorUserId, x.ClientOperationId });
                    table.ForeignKey(
                        name: "FK_SchoolPeopleImportReceipts_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalSchema: "organization",
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolPeopleImportReceipts_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrganizationPersons_ImportedRoleIntent",
                schema: "organization",
                table: "OrganizationPersons",
                sql: "[ImportedRoleIntent] IS NULL OR ([ImportedRoleIntent] IN (1, 2) AND [CreationOperationId] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolPeopleImportReceipts_ActorUserId",
                schema: "organization",
                table: "SchoolPeopleImportReceipts",
                column: "ActorUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SchoolPeopleImportReceipts",
                schema: "organization");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrganizationPersons_ImportedRoleIntent",
                schema: "organization",
                table: "OrganizationPersons");

            migrationBuilder.DropColumn(
                name: "PhysicalLocation",
                schema: "academic",
                table: "Sessions");

            migrationBuilder.DropColumn(
                name: "Address",
                schema: "organization",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                schema: "organization",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "organization",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Rules",
                schema: "organization",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "SettingsUpdatedAtUtc",
                schema: "organization",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ImportedRoleIntent",
                schema: "organization",
                table: "OrganizationPersons");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "academic",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "academic",
                table: "AcademicPeriods");
        }
    }
}
