using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BaseCompanyId",
                table: "Companies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanySignPath",
                table: "Companies",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Companies_BaseCompanyId",
                table: "Companies",
                column: "BaseCompanyId");

            migrationBuilder.AddForeignKey(
                name: "FK_Companies_Companies_BaseCompanyId",
                table: "Companies",
                column: "BaseCompanyId",
                principalTable: "Companies",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Companies_Companies_BaseCompanyId",
                table: "Companies");

            migrationBuilder.DropIndex(
                name: "IX_Companies_BaseCompanyId",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "BaseCompanyId",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "CompanySignPath",
                table: "Companies");
        }
    }
}
