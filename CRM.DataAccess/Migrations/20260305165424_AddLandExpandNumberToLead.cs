using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddLandExpandNumberToLead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LandExpandNumber",
                table: "Leads",
                type: "text",
                nullable: true);

            // Populate existing ClosedWon leads with sequential LE numbers based on DateAdded
            migrationBuilder.Sql(@"
                WITH numbered_land_expand AS (
                    SELECT ""Id"", 
                           ROW_NUMBER() OVER (ORDER BY ""DateAdded"") as row_num
                    FROM ""Leads""
                    WHERE ""IsDeleted"" = false AND ""LeadStatus"" = 6
                )
                UPDATE ""Leads""
                SET ""LandExpandNumber"" = 'LE-' || LPAD(numbered_land_expand.row_num::text, 5, '0')
                FROM numbered_land_expand
                WHERE ""Leads"".""Id"" = numbered_land_expand.""Id"";
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LandExpandNumber",
                table: "Leads");
        }
    }
}
