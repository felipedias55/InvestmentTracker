using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InvestmentTracker.PersonalFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitializePersonalFinance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "PersonalFinance");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The schema also contains the migration history table.
        }
    }
}
