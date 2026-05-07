using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class UpdateDealLeadForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Deals_Leads_LeadId",
                table: "Deals");

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_Leads_LeadId",
                table: "Deals",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Deals_Leads_LeadId",
                table: "Deals");

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_Leads_LeadId",
                table: "Deals",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id");
        }
    }
}
