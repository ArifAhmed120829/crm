using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class removeNewTableCampaign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Department",
                table: "CampaignAssignments");

            migrationBuilder.DropColumn(
                name: "EndDate",
                table: "CampaignAssignments");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "CampaignAssignments");

            migrationBuilder.AddColumn<Guid>(
                name: "AssignedByUserId",
                table: "CampaignAssignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAssignments_AssignedByUserId",
                table: "CampaignAssignments",
                column: "AssignedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignAssignments_Users_AssignedByUserId",
                table: "CampaignAssignments",
                column: "AssignedByUserId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CampaignAssignments_Users_AssignedByUserId",
                table: "CampaignAssignments");

            migrationBuilder.DropIndex(
                name: "IX_CampaignAssignments_AssignedByUserId",
                table: "CampaignAssignments");

            migrationBuilder.DropColumn(
                name: "AssignedByUserId",
                table: "CampaignAssignments");

            migrationBuilder.AddColumn<string>(
                name: "Department",
                table: "CampaignAssignments",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EndDate",
                table: "CampaignAssignments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartDate",
                table: "CampaignAssignments",
                type: "timestamp with time zone",
                nullable: true);
        }
    }
}
