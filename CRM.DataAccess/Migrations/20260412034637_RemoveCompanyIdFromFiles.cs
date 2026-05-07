using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class RemoveCompanyIdFromFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Files_Companies_CompanyId",
                table: "Files");

            migrationBuilder.DropIndex(
                name: "IX_Files_CompanyId",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "DateAdded",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "DateDeleted",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "DateUpdated",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Serial",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "UpdatedByUserId",
                table: "Files");

            migrationBuilder.AlterColumn<Guid>(
                name: "FolderId",
                table: "Files",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "FolderId",
                table: "Files",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Files",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "CreatedByUserId",
                table: "Files",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateAdded",
                table: "Files",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateDeleted",
                table: "Files",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateUpdated",
                table: "Files",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Files",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Serial",
                table: "Files",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedByUserId",
                table: "Files",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_CompanyId",
                table: "Files",
                column: "CompanyId",
                filter: "\"IsDeleted\" = false");

            migrationBuilder.AddForeignKey(
                name: "FK_Files_Companies_CompanyId",
                table: "Files",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
