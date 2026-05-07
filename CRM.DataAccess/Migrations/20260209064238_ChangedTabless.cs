using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class ChangedTabless : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Designation",
                table: "PreScanLeads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Document",
                table: "PreScanLeads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentOriginalName",
                table: "PreScanLeads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Employee",
                table: "PreScanLeads",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EndDate",
                table: "PreScanLeads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LeadAssigned",
                table: "PreScanLeads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LeadType",
                table: "PreScanLeads",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerName",
                table: "PreScanLeads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductCode",
                table: "PreScanLeads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductLogo",
                table: "PreScanLeads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductName",
                table: "PreScanLeads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartDate",
                table: "PreScanLeads",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Designation",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "Document",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "DocumentOriginalName",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "Employee",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "EndDate",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "LeadAssigned",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "LeadType",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "OwnerName",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "ProductCode",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "ProductLogo",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "ProductName",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "PreScanLeads");
        }
    }
}
