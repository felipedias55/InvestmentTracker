using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalFinanceRecurrenceMaintenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExpenseRecurrenceRevisions",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FromPosition = table.Column<int>(type: "int", nullable: false),
                    Competence = table.Column<DateOnly>(type: "date", nullable: false),
                    Due = table.Column<DateOnly>(type: "date", nullable: false),
                    CompetenceDay = table.Column<int>(type: "int", nullable: false),
                    DueDay = table.Column<int>(type: "int", nullable: false),
                    IntervalMonths = table.Column<int>(type: "int", nullable: false),
                    EndCompetence = table.Column<DateOnly>(type: "date", nullable: true),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    Estimated = table.Column<bool>(type: "bit", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseRecurrenceRevisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseRecurrenceRevisions_ExpenseCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "PersonalFinance",
                        principalTable: "ExpenseCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseRecurrenceRevisions_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseRecurrenceRevisions_CategoryId",
                schema: "PersonalFinance",
                table: "ExpenseRecurrenceRevisions",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseRecurrenceRevisions_ExpenseId_FromPosition",
                schema: "PersonalFinance",
                table: "ExpenseRecurrenceRevisions",
                columns: new[] { "ExpenseId", "FromPosition" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExpenseRecurrenceRevisions",
                schema: "PersonalFinance");
        }
    }
}
