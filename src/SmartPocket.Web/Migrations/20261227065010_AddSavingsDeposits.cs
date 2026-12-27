using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartPocket.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddSavingsDeposits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SavingsDeposits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    SavingsGoalId = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RequestKey = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavingsDeposits", x => x.Id);
                    table.CheckConstraint("CK_SavingsDeposits_Amount", "CAST(Amount AS NUMERIC) > 0");
                    table.CheckConstraint("CK_SavingsDeposits_RequestKey", "length(trim(RequestKey)) > 0");
                    table.ForeignKey(
                        name: "FK_SavingsDeposits_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SavingsDeposits_SavingsGoals_SavingsGoalId_UserId",
                        columns: x => new { x.SavingsGoalId, x.UserId },
                        principalTable: "SavingsGoals",
                        principalColumns: new[] { "Id", "UserId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SavingsDeposits_SavingsGoalId_UserId",
                table: "SavingsDeposits",
                columns: new[] { "SavingsGoalId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_SavingsDeposits_UserId_RequestKey",
                table: "SavingsDeposits",
                columns: new[] { "UserId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavingsDeposits_UserId_SavingsGoalId",
                table: "SavingsDeposits",
                columns: new[] { "UserId", "SavingsGoalId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SavingsDeposits");
        }
    }
}
