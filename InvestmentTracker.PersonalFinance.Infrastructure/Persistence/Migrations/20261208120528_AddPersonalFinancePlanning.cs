using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalFinancePlanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExpenseReserves",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Position = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseReserves", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseReserves_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseReserves_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MonthlyBudgets",
                schema: "PersonalFinance",
                columns: table => new
                {
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Limit = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthlyBudgets", x => new { x.AccountId, x.CategoryId, x.Month });
                    table.ForeignKey(
                        name: "FK_MonthlyBudgets_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MonthlyBudgets_ExpenseCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "PersonalFinance",
                        principalTable: "ExpenseCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SafetyMargins",
                schema: "PersonalFinance",
                columns: table => new
                {
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SafetyMargins", x => x.AccountId);
                    table.ForeignKey(
                        name: "FK_SafetyMargins_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseReserves_AccountId",
                schema: "PersonalFinance",
                table: "ExpenseReserves",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseReserves_ExpenseId_Position",
                schema: "PersonalFinance",
                table: "ExpenseReserves",
                columns: new[] { "ExpenseId", "Position" },
                unique: true,
                filter: "[ExpenseId] IS NOT NULL AND [Position] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyBudgets_CategoryId",
                schema: "PersonalFinance",
                table: "MonthlyBudgets",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyBudgets_Month",
                schema: "PersonalFinance",
                table: "MonthlyBudgets",
                column: "Month");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExpenseReserves",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "MonthlyBudgets",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "SafetyMargins",
                schema: "PersonalFinance");
        }
    }
}
