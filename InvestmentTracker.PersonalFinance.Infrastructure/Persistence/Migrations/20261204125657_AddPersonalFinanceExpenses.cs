using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalFinanceExpenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Expenses",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Merchant = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    ForReview = table.Column<bool>(type: "bit", nullable: false),
                    Estimated = table.Column<bool>(type: "bit", nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: true),
                    CardId = table.Column<int>(type: "int", nullable: true),
                    Credit = table.Column<bool>(type: "bit", nullable: false),
                    FirstCompetence = table.Column<DateOnly>(type: "date", nullable: false),
                    FirstDue = table.Column<DateOnly>(type: "date", nullable: false),
                    IntervalMonths = table.Column<int>(type: "int", nullable: false),
                    Count = table.Column<int>(type: "int", nullable: true),
                    EndCompetence = table.Column<DateOnly>(type: "date", nullable: true),
                    CancelFrom = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Expenses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Expenses_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_Cards_CardId",
                        column: x => x.CardId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Cards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Expenses_ExpenseCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "PersonalFinance",
                        principalTable: "ExpenseCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseOccurrences",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: true),
                    CategoryId = table.Column<int>(type: "int", nullable: true),
                    Competence = table.Column<DateOnly>(type: "date", nullable: true),
                    Due = table.Column<DateOnly>(type: "date", nullable: true),
                    Estimated = table.Column<bool>(type: "bit", nullable: true),
                    Cancelled = table.Column<bool>(type: "bit", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseOccurrences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseOccurrences_ExpenseCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "PersonalFinance",
                        principalTable: "ExpenseCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseOccurrences_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExpensePauses",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FromPosition = table.Column<int>(type: "int", nullable: false),
                    ResumeOn = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpensePauses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpensePauses_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseRevisions",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FromPosition = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseRevisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseRevisions_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExpenseSettlements",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    OriginalId = table.Column<int>(type: "int", nullable: true),
                    AccountId = table.Column<int>(type: "int", nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    OccurrenceId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseSettlements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseSettlements_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExpenseSettlements_ExpenseOccurrences_OccurrenceId",
                        column: x => x.OccurrenceId,
                        principalSchema: "PersonalFinance",
                        principalTable: "ExpenseOccurrences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExpenseSettlements_ExpenseSettlements_OriginalId",
                        column: x => x.OriginalId,
                        principalSchema: "PersonalFinance",
                        principalTable: "ExpenseSettlements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseOccurrences_CategoryId",
                schema: "PersonalFinance",
                table: "ExpenseOccurrences",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseOccurrences_ExpenseId_Position",
                schema: "PersonalFinance",
                table: "ExpenseOccurrences",
                columns: new[] { "ExpenseId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpensePauses_ExpenseId_FromPosition_ResumeOn",
                schema: "PersonalFinance",
                table: "ExpensePauses",
                columns: new[] { "ExpenseId", "FromPosition", "ResumeOn" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseRevisions_ExpenseId_FromPosition",
                schema: "PersonalFinance",
                table: "ExpenseRevisions",
                columns: new[] { "ExpenseId", "FromPosition" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_AccountId",
                schema: "PersonalFinance",
                table: "Expenses",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_CardId",
                schema: "PersonalFinance",
                table: "Expenses",
                column: "CardId");

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_CategoryId",
                schema: "PersonalFinance",
                table: "Expenses",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseSettlements_AccountId_Date",
                schema: "PersonalFinance",
                table: "ExpenseSettlements",
                columns: new[] { "AccountId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseSettlements_Date",
                schema: "PersonalFinance",
                table: "ExpenseSettlements",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseSettlements_OccurrenceId_RequestId",
                schema: "PersonalFinance",
                table: "ExpenseSettlements",
                columns: new[] { "OccurrenceId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseSettlements_OriginalId",
                schema: "PersonalFinance",
                table: "ExpenseSettlements",
                column: "OriginalId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExpensePauses",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "ExpenseRevisions",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "ExpenseSettlements",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "ExpenseOccurrences",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "Expenses",
                schema: "PersonalFinance");
        }
    }
}
