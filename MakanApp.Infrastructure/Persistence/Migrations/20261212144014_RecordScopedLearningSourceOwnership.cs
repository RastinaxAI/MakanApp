using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakanApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecordScopedLearningSourceOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UploadedByRole",
                schema: "storage",
                table: "FileAssets",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PrivateKind",
                schema: "knowledge",
                table: "EducationalSources",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PrivateLearnerId",
                schema: "knowledge",
                table: "EducationalSources",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PrivateMembershipId",
                schema: "knowledge",
                table: "EducationalSources",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PrivateOrganizationId",
                schema: "knowledge",
                table: "EducationalSources",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_FileAssets_UploadedByRole",
                schema: "storage",
                table: "FileAssets",
                sql: "[UploadedByRole] IS NULL OR ([OrganizationId] IS NOT NULL AND [UploadedByRole] IN (1,2,3,4))");

            migrationBuilder.CreateIndex(
                name: "IX_EducationalSources_PrivateOrganizationId_PrivateLearnerId",
                schema: "knowledge",
                table: "EducationalSources",
                columns: new[] { "PrivateOrganizationId", "PrivateLearnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_EducationalSources_PrivateOrganizationId_PrivateMembershipId",
                schema: "knowledge",
                table: "EducationalSources",
                columns: new[] { "PrivateOrganizationId", "PrivateMembershipId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_EducationalSources_PrivateLearningOwner",
                schema: "knowledge",
                table: "EducationalSources",
                sql: "([PrivateKind] IS NULL AND [PrivateOrganizationId] IS NULL AND [PrivateMembershipId] IS NULL AND [PrivateLearnerId] IS NULL) OR ([PrivateKind] IS NOT NULL AND [Scope]=1 AND [PrivateOrganizationId] IS NOT NULL AND [PrivateMembershipId] IS NOT NULL AND (([PrivateKind]=1 AND [PrivateLearnerId] IS NULL) OR ([PrivateKind]=2 AND [PrivateLearnerId] IS NOT NULL)))");

            migrationBuilder.AddForeignKey(
                name: "FK_EducationalSources_Memberships_PrivateOrganizationId_PrivateMembershipId",
                schema: "knowledge",
                table: "EducationalSources",
                columns: new[] { "PrivateOrganizationId", "PrivateMembershipId" },
                principalSchema: "organization",
                principalTable: "Memberships",
                principalColumns: new[] { "OrganizationId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EducationalSources_OrganizationPersons_PrivateOrganizationId_PrivateLearnerId",
                schema: "knowledge",
                table: "EducationalSources",
                columns: new[] { "PrivateOrganizationId", "PrivateLearnerId" },
                principalSchema: "organization",
                principalTable: "OrganizationPersons",
                principalColumns: new[] { "OrganizationId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EducationalSources_Memberships_PrivateOrganizationId_PrivateMembershipId",
                schema: "knowledge",
                table: "EducationalSources");

            migrationBuilder.DropForeignKey(
                name: "FK_EducationalSources_OrganizationPersons_PrivateOrganizationId_PrivateLearnerId",
                schema: "knowledge",
                table: "EducationalSources");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FileAssets_UploadedByRole",
                schema: "storage",
                table: "FileAssets");

            migrationBuilder.DropIndex(
                name: "IX_EducationalSources_PrivateOrganizationId_PrivateLearnerId",
                schema: "knowledge",
                table: "EducationalSources");

            migrationBuilder.DropIndex(
                name: "IX_EducationalSources_PrivateOrganizationId_PrivateMembershipId",
                schema: "knowledge",
                table: "EducationalSources");

            migrationBuilder.DropCheckConstraint(
                name: "CK_EducationalSources_PrivateLearningOwner",
                schema: "knowledge",
                table: "EducationalSources");

            migrationBuilder.DropColumn(
                name: "UploadedByRole",
                schema: "storage",
                table: "FileAssets");

            migrationBuilder.DropColumn(
                name: "PrivateKind",
                schema: "knowledge",
                table: "EducationalSources");

            migrationBuilder.DropColumn(
                name: "PrivateLearnerId",
                schema: "knowledge",
                table: "EducationalSources");

            migrationBuilder.DropColumn(
                name: "PrivateMembershipId",
                schema: "knowledge",
                table: "EducationalSources");

            migrationBuilder.DropColumn(
                name: "PrivateOrganizationId",
                schema: "knowledge",
                table: "EducationalSources");
        }
    }
}
