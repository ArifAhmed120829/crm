using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddLeadNumberToLead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LeadNumber",
                table: "Leads",
                type: "text",
                nullable: true);

            // Populate existing leads with sequential lead numbers based on DateAdded
            migrationBuilder.Sql(@"
                WITH numbered_leads AS (
                    SELECT ""Id"", 
                           ROW_NUMBER() OVER (ORDER BY ""DateAdded"") as row_num
                    FROM ""Leads""
                    WHERE ""IsDeleted"" = false
                )
                UPDATE ""Leads""
                SET ""LeadNumber"" = 'L-' || LPAD(numbered_leads.row_num::text, 5, '0')
                FROM numbered_leads
                WHERE ""Leads"".""Id"" = numbered_leads.""Id"";
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LeadNumber",
                table: "Leads");
        }
    }
}
