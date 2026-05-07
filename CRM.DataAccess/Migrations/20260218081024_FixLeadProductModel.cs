using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class FixLeadProductModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LeadProducts_Companies_CompanyId",
                table: "LeadProducts");

            migrationBuilder.DropIndex(
                name: "IX_LeadProducts_CompanyId",
                table: "LeadProducts");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "LeadProducts");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "LeadProducts");

            migrationBuilder.DropColumn(
                name: "DateAdded",
                table: "LeadProducts");

            migrationBuilder.DropColumn(
                name: "DateDeleted",
                table: "LeadProducts");

            migrationBuilder.DropColumn(
                name: "DateUpdated",
                table: "LeadProducts");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "LeadProducts");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "LeadProducts");

            migrationBuilder.DropColumn(
                name: "Serial",
                table: "LeadProducts");

            migrationBuilder.DropColumn(
                name: "UpdatedByUserId",
                table: "LeadProducts");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "LeadProducts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "CreatedByUserId",
                table: "LeadProducts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateAdded",
                table: "LeadProducts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateDeleted",
                table: "LeadProducts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateUpdated",
                table: "LeadProducts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "LeadProducts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "LeadProducts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Serial",
                table: "LeadProducts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedByUserId",
                table: "LeadProducts",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_LeadProducts_CompanyId",
                table: "LeadProducts",
                column: "CompanyId");

            migrationBuilder.AddForeignKey(
                name: "FK_LeadProducts_Companies_CompanyId",
                table: "LeadProducts",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
