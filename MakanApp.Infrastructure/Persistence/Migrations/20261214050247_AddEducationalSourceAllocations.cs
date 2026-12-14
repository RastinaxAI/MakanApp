using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakanApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEducationalSourceAllocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EducationalSourceAllocations",
                schema: "knowledge",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceVersion = table.Column<int>(type: "int", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EducationalSourceAllocations", x => x.Id);
                    table.CheckConstraint("CK_SourceAllocation_OneTarget", "([ClassId] IS NOT NULL AND [CourseId] IS NULL) OR ([ClassId] IS NULL AND [CourseId] IS NOT NULL)");
                    table.CheckConstraint("CK_SourceAllocation_Revocation", "[SourceVersion]>0 AND (([RevokedAtUtc] IS NULL AND [RevokedByUserId] IS NULL) OR ([RevokedAtUtc] IS NOT NULL AND [RevokedByUserId] IS NOT NULL AND [RevokedAtUtc]>=[AssignedAtUtc]))");
                    table.ForeignKey(
                        name: "FK_EducationalSourceAllocations_Classes_OrganizationId_ClassId",
                        columns: x => new { x.OrganizationId, x.ClassId },
                        principalSchema: "academic",
                        principalTable: "Classes",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EducationalSourceAllocations_Courses_OrganizationId_CourseId",
                        columns: x => new { x.OrganizationId, x.CourseId },
                        principalSchema: "academic",
                        principalTable: "Courses",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EducationalSourceAllocations_EducationalSourceVersions_SourceId_SourceVersion",
                        columns: x => new { x.SourceId, x.SourceVersion },
                        principalSchema: "knowledge",
                        principalTable: "EducationalSourceVersions",
                        principalColumns: new[] { "SourceId", "Number" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EducationalSourceAllocations_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalSchema: "organization",
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EducationalSourceAllocations_Users_AssignedByUserId",
                        column: x => x.AssignedByUserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EducationalSourceAllocations_Users_RevokedByUserId",
                        column: x => x.RevokedByUserId,
                        principalSchema: "identity",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EducationalSourceAllocations_AssignedByUserId",
                schema: "knowledge",
                table: "EducationalSourceAllocations",
                column: "AssignedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EducationalSourceAllocations_OrganizationId_ClassId_SourceId",
                schema: "knowledge",
                table: "EducationalSourceAllocations",
                columns: new[] { "OrganizationId", "ClassId", "SourceId" },
                filter: "[ClassId] IS NOT NULL AND [RevokedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EducationalSourceAllocations_OrganizationId_CourseId",
                schema: "knowledge",
                table: "EducationalSourceAllocations",
                columns: new[] { "OrganizationId", "CourseId" });

            migrationBuilder.CreateIndex(
                name: "IX_EducationalSourceAllocations_RevokedByUserId",
                schema: "knowledge",
                table: "EducationalSourceAllocations",
                column: "RevokedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EducationalSourceAllocations_SourceId_ClassId",
                schema: "knowledge",
                table: "EducationalSourceAllocations",
                columns: new[] { "SourceId", "ClassId" },
                unique: true,
                filter: "[ClassId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EducationalSourceAllocations_SourceId_CourseId",
                schema: "knowledge",
                table: "EducationalSourceAllocations",
                columns: new[] { "SourceId", "CourseId" },
                unique: true,
                filter: "[CourseId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EducationalSourceAllocations_SourceId_SourceVersion",
                schema: "knowledge",
                table: "EducationalSourceAllocations",
                columns: new[] { "SourceId", "SourceVersion" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [knowledge].[EducationalSourceAllocations])
                    THROW 51072, N'تاریخچهٔ تخصیص‌ها به طرح بازیابی مستقل نیاز دارد.', 1;
                """);

            migrationBuilder.DropTable(
                name: "EducationalSourceAllocations",
                schema: "knowledge");
        }
    }
}
