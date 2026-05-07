using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddContactPersonsToAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AccountId",
                table: "ContactPersons",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContactPersons_AccountId",
                table: "ContactPersons",
                column: "AccountId");

            migrationBuilder.AddForeignKey(
                name: "FK_ContactPersons_Accounts_AccountId",
                table: "ContactPersons",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ContactPersons_Accounts_AccountId",
                table: "ContactPersons");

            migrationBuilder.DropIndex(
                name: "IX_ContactPersons_AccountId",
                table: "ContactPersons");

            migrationBuilder.DropColumn(
                name: "AccountId",
                table: "ContactPersons");
        }
    }
}
