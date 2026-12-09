using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalFinanceCashMovements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "OpeningLocked",
                schema: "PersonalFinance",
                table: "Accounts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CashMovements",
                schema: "PersonalFinance",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    SourceAccountId = table.Column<int>(type: "int", nullable: true),
                    SourceCurrency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: true),
                    SourceAmount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: true),
                    DestinationAccountId = table.Column<int>(type: "int", nullable: true),
                    DestinationCurrency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: true),
                    DestinationAmount = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: true),
                    BalanceBefore = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: true),
                    ObservedBalance = table.Column<decimal>(type: "decimal(19,2)", precision: 19, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashMovements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashMovements_Accounts_DestinationAccountId",
                        column: x => x.DestinationAccountId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashMovements_Accounts_SourceAccountId",
                        column: x => x.SourceAccountId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_Date",
                schema: "PersonalFinance",
                table: "CashMovements",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_DestinationAccountId_Date",
                schema: "PersonalFinance",
                table: "CashMovements",
                columns: new[] { "DestinationAccountId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_RequestId",
                schema: "PersonalFinance",
                table: "CashMovements",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_SourceAccountId_Date",
                schema: "PersonalFinance",
                table: "CashMovements",
                columns: new[] { "SourceAccountId", "Date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CashMovements",
                schema: "PersonalFinance");

            migrationBuilder.DropColumn(
                name: "OpeningLocked",
                schema: "PersonalFinance",
                table: "Accounts");
        }
    }
}
