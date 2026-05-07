using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class NewCol : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ClientCompanies_Companies_CompanyId",
                table: "ClientCompanies");

            

            // migrationBuilder.AddColumn<DateTime>(
            //     name: "LastLoginDate",
            //     table: "Users",
            //     type: "timestamp with time zone",
            //     nullable: true);

            // migrationBuilder.AddColumn<string>(
            //     name: "PasswordHash",
            //     table: "Users",
            //     type: "text",
            //     nullable: true);

            // migrationBuilder.AddColumn<string>(
            //     name: "Zone",
            //     table: "Users",
            //     type: "text",
            //     nullable: true);

            migrationBuilder.Sql(
                @"ALTER TABLE ""ClientCompanies"" 
                  ALTER COLUMN ""CompType"" TYPE jsonb 
                  USING ""CompType""::text::jsonb;");


            // migrationBuilder.AddColumn<string>(
            //     name: "LogoPath",
            //     table: "ClientCompanies",
            //     type: "text",
            //     nullable: true);

            // migrationBuilder.CreateTable(
            //     name: "Communications",
            //     columns: table => new
            //     {
            //         Id = table.Column<Guid>(type: "uuid", nullable: false),
            //         Name = table.Column<string>(type: "text", nullable: false),
            //         IsActive = table.Column<bool>(type: "boolean", nullable: false),
            //         CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
            //         Serial = table.Column<int>(type: "integer", nullable: true),
            //         CreatedByUserId = table.Column<string>(type: "text", nullable: true),
            //         UpdatedByUserId = table.Column<string>(type: "text", nullable: true),
            //         IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
            //         DateAdded = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            //         DateDeleted = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            //         DateUpdated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            //     },
            //     constraints: table =>
            //     {
            //         table.PrimaryKey("PK_Communications", x => x.Id);
            //         table.ForeignKey(
            //             name: "FK_Communications_Companies_CompanyId",
            //             column: x => x.CompanyId,
            //             principalTable: "Companies",
            //             principalColumn: "Id",
            //             onDelete: ReferentialAction.Cascade);
            //     });

            // migrationBuilder.CreateIndex(
            //     name: "IX_Communications_CompanyId",
            //     table: "Communications",
            //     column: "CompanyId");

            migrationBuilder.AddForeignKey(
                name: "FK_ClientCompanies_Companies_CompanyId",
                table: "ClientCompanies",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ClientCompanies_Companies_CompanyId",
                table: "ClientCompanies");

            // migrationBuilder.DropTable(
            //     name: "Communications");

            // migrationBuilder.DropColumn(
            //     name: "LastLoginDate",
            //     table: "Users");

            // migrationBuilder.DropColumn(
            //     name: "PasswordHash",
            //     table: "Users");

            // migrationBuilder.DropColumn(
            //     name: "Zone",
            //     table: "Users");

            // migrationBuilder.DropColumn(
            //     name: "LogoPath",
            //     table: "ClientCompanies");

            migrationBuilder.AlterColumn<int>(
                name: "CompType",
                table: "ClientCompanies",
                type: "integer",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ClientCompanies_Companies_CompanyId",
                table: "ClientCompanies",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
