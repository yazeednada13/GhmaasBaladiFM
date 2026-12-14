using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhmaasBaladi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BranchOpeningHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "opening_hours",
                table: "branches",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            // The real hours of the branches the seeder registered; an admin can change them from the console.
            migrationBuilder.Sql("""
                UPDATE branches SET opening_hours = '11 ص – 2/3 ص' WHERE code = 'TAB-01' AND opening_hours IS NULL;
                UPDATE branches SET opening_hours = '10 ص – 2/3 ص' WHERE code = 'MKH-01' AND opening_hours IS NULL;
                UPDATE branches SET opening_hours = '12 م – 6 ص' WHERE code = 'MAD-01' AND opening_hours IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "opening_hours",
                table: "branches");
        }
    }
}
