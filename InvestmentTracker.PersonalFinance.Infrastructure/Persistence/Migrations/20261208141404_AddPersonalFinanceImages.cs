using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalFinanceImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImageVersion",
                schema: "PersonalFinance",
                table: "CreditCardStatements",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageVersion",
                schema: "PersonalFinance",
                table: "Cards",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CardImages",
                schema: "PersonalFinance",
                columns: table => new
                {
                    CardId = table.Column<int>(type: "int", nullable: false),
                    Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CardImages", x => x.CardId);
                    table.ForeignKey(
                        name: "FK_CardImages_Cards_CardId",
                        column: x => x.CardId,
                        principalSchema: "PersonalFinance",
                        principalTable: "Cards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StatementImages",
                schema: "PersonalFinance",
                columns: table => new
                {
                    StatementId = table.Column<int>(type: "int", nullable: false),
                    Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatementImages", x => x.StatementId);
                    table.ForeignKey(
                        name: "FK_StatementImages_CreditCardStatements_StatementId",
                        column: x => x.StatementId,
                        principalSchema: "PersonalFinance",
                        principalTable: "CreditCardStatements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CardImages",
                schema: "PersonalFinance");

            migrationBuilder.DropTable(
                name: "StatementImages",
                schema: "PersonalFinance");

            migrationBuilder.DropColumn(
                name: "ImageVersion",
                schema: "PersonalFinance",
                table: "CreditCardStatements");

            migrationBuilder.DropColumn(
                name: "ImageVersion",
                schema: "PersonalFinance",
                table: "Cards");
        }
    }
}
