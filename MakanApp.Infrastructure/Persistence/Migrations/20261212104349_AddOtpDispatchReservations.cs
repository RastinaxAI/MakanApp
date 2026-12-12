using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MakanApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOtpDispatchReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OtpDispatchReservations",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientKey = table.Column<string>(type: "char(64)", nullable: false),
                    ReservedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OtpDispatchReservations", x => x.Id);
                    table.CheckConstraint("CK_OtpDispatchReservations_Window", "[ExpiresAtUtc] > [ReservedAtUtc]");
                });

            migrationBuilder.CreateIndex(
                name: "IX_OtpDispatchReservations_ExpiresAtUtc",
                schema: "identity",
                table: "OtpDispatchReservations",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_OtpDispatchReservations_RecipientKey_ReservedAtUtc",
                schema: "identity",
                table: "OtpDispatchReservations",
                columns: new[] { "RecipientKey", "ReservedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OtpDispatchReservations",
                schema: "identity");
        }
    }
}
