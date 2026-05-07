using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddNewuserID : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignedToUserId",
                table: "PreScanLeads",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AssignedUserId",
                table: "PreScanLeads",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PreScanLeads_AssignedUserId",
                table: "PreScanLeads",
                column: "AssignedUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_PreScanLeads_Users_AssignedUserId",
                table: "PreScanLeads",
                column: "AssignedUserId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PreScanLeads_Users_AssignedUserId",
                table: "PreScanLeads");

            migrationBuilder.DropIndex(
                name: "IX_PreScanLeads_AssignedUserId",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "AssignedToUserId",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "AssignedUserId",
                table: "PreScanLeads");
        }
    }
}
