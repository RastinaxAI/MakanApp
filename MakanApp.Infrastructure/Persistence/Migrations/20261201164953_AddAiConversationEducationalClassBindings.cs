using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakanApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiConversationEducationalClassBindings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EducationalClassIds",
                schema: "intelligence",
                table: "AiConversations",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValueSql: "N'[]'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AiConversations_EducationalClasses",
                schema: "intelligence",
                table: "AiConversations",
                sql: "ISJSON([EducationalClassIds]) = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // حذف مرجع مجوز History موجود مجاز نیست؛ rollback نیازمند تصمیم صریح نگه‌داری داده است.
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [intelligence].[AiConversations] WHERE [EducationalClassIds] <> N'[]') THROW 51000, 'Educational history bindings prevent rollback.', 1;");
            migrationBuilder.DropCheckConstraint(
                name: "CK_AiConversations_EducationalClasses",
                schema: "intelligence",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "EducationalClassIds",
                schema: "intelligence",
                table: "AiConversations");
        }
    }
}
