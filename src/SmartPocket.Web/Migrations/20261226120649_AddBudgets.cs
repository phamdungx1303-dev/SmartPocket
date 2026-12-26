using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartPocket.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddBudgets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Budgets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    CategoryId = table.Column<int>(type: "INTEGER", nullable: false),
                    CategoryType = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    MonthStart = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    LimitAmount = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Budgets", x => x.Id);
                    table.CheckConstraint("CK_Budgets_CategoryType", "CategoryType = 'Expense'");
                    table.CheckConstraint("CK_Budgets_LimitAmount", "CAST(LimitAmount AS NUMERIC) > 0");
                    table.CheckConstraint("CK_Budgets_MonthStart", "substr(MonthStart, 9, 2) = '01'");
                    table.ForeignKey(
                        name: "FK_Budgets_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Budgets_Categories_CategoryId_UserId_CategoryType",
                        columns: x => new { x.CategoryId, x.UserId, x.CategoryType },
                        principalTable: "Categories",
                        principalColumns: new[] { "Id", "UserId", "Type" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_CategoryId_UserId_CategoryType",
                table: "Budgets",
                columns: new[] { "CategoryId", "UserId", "CategoryType" });

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_UserId_CategoryId_MonthStart",
                table: "Budgets",
                columns: new[] { "UserId", "CategoryId", "MonthStart" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Budgets");
        }
    }
}
