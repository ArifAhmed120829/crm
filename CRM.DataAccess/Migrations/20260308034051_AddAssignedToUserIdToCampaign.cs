using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddAssignedToUserIdToCampaign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignedToUserId",
                table: "Campaigns",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_AssignedToUserId",
                table: "Campaigns",
                column: "AssignedToUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Campaigns_Users_AssignedToUserId",
                table: "Campaigns",
                column: "AssignedToUserId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Campaigns_Users_AssignedToUserId",
                table: "Campaigns");

            migrationBuilder.DropIndex(
                name: "IX_Campaigns_AssignedToUserId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "AssignedToUserId",
                table: "Campaigns");
        }
    }
}
