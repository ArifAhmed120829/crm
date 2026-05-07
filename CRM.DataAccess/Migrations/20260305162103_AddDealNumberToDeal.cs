using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddDealNumberToDeal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DealNumber",
                table: "Deals",
                type: "text",
                nullable: true);

            // Populate existing deals with sequential deal numbers based on DateAdded
            migrationBuilder.Sql(@"
                WITH numbered_deals AS (
                    SELECT ""Id"", 
                           ROW_NUMBER() OVER (ORDER BY ""DateAdded"") as row_num
                    FROM ""Deals""
                    WHERE ""IsDeleted"" = false
                )
                UPDATE ""Deals""
                SET ""DealNumber"" = 'D-' || LPAD(numbered_deals.row_num::text, 5, '0')
                FROM numbered_deals
                WHERE ""Deals"".""Id"" = numbered_deals.""Id"";
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DealNumber",
                table: "Deals");
        }
    }
}
