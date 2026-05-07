using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddDealIdToAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DealId",
                table: "Accounts",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_DealId",
                table: "Accounts",
                column: "DealId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Deals_DealId",
                table: "Accounts",
                column: "DealId",
                principalTable: "Deals",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_Deals_DealId",
                table: "Accounts");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_DealId",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "DealId",
                table: "Accounts");
        }
    }
}
