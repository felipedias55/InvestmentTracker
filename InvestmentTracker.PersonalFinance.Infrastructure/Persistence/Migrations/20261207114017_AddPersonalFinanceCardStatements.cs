using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalFinanceCardStatements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CreditCardStatements",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CardId = table.Column<int>(type: "int", nullable: false),
                    Cycle = table.Column<DateOnly>(type: "date", nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    ClosingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PlannedAccountId = table.Column<int>(type: "int", nullable: true),
                    OfficialTotal = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: true),
                    Equivalent = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: true),
                    EquivalentFor = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CreditCardStatements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CreditCardStatements_Accounts_PlannedAccountId",
                        column: x => x.PlannedAccountId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CreditCardStatements_Cards_CardId",
                        column: x => x.CardId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Cards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StatementAdjustments",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    StatementId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatementAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StatementAdjustments_CreditCardStatements_StatementId",
                        column: x => x.StatementId,
                        principalSchema: "PersonalFinance",
                        principalTable: "CreditCardStatements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StatementEntries",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExpenseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    CreditRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StatementId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatementEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StatementEntries_CreditCardStatements_StatementId",
                        column: x => x.StatementId,
                        principalSchema: "PersonalFinance",
                        principalTable: "CreditCardStatements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StatementEntries_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StatementPayments",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    AccountAmount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: false),
                    AccountCurrency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    StatementId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatementPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StatementPayments_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StatementPayments_CreditCardStatements_StatementId",
                        column: x => x.StatementId,
                        principalSchema: "PersonalFinance",
                        principalTable: "CreditCardStatements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CreditCardStatements_CardId_Cycle",
                schema: "PersonalFinance",
                table: "CreditCardStatements",
                columns: new[] { "CardId", "Cycle" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CreditCardStatements_PlannedAccountId",
                schema: "PersonalFinance",
                table: "CreditCardStatements",
                column: "PlannedAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_StatementAdjustments_StatementId_RequestId",
                schema: "PersonalFinance",
                table: "StatementAdjustments",
                columns: new[] { "StatementId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StatementEntries_ExpenseId_Position",
                schema: "PersonalFinance",
                table: "StatementEntries",
                columns: new[] { "ExpenseId", "Position" },
                unique: true,
                filter: "[CreditRequestId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StatementEntries_ExpenseId_Position_CreditRequestId",
                schema: "PersonalFinance",
                table: "StatementEntries",
                columns: new[] { "ExpenseId", "Position", "CreditRequestId" },
                unique: true,
                filter: "[CreditRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StatementEntries_StatementId",
                schema: "PersonalFinance",
                table: "StatementEntries",
                column: "StatementId");

            migrationBuilder.CreateIndex(
                name: "IX_StatementPayments_AccountId_Date",
                schema: "PersonalFinance",
                table: "StatementPayments",
                columns: new[] { "AccountId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_StatementPayments_Date",
                schema: "PersonalFinance",
                table: "StatementPayments",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_StatementPayments_StatementId_RequestId",
                schema: "PersonalFinance",
                table: "StatementPayments",
                columns: new[] { "StatementId", "RequestId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StatementAdjustments",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "StatementEntries",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "StatementPayments",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "CreditCardStatements",
                schema: "PersonalFinance");
        }
    }
}
