using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class UpdateDealModelWithContactPersonsAndFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Deals_ClientCompanies_ClientCompanyId",
                table: "Deals");

            migrationBuilder.DropForeignKey(
                name: "FK_Deals_Leads_LeadId",
                table: "Deals");

            migrationBuilder.DropForeignKey(
                name: "FK_Deals_Pipelines_PipelinesId",
                table: "Deals");

            migrationBuilder.DropForeignKey(
                name: "FK_Deals_Products_ProductId",
                table: "Deals");

            migrationBuilder.AlterColumn<Guid>(
                name: "ProductId",
                table: "Deals",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "PipelinesId",
                table: "Deals",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "LeadId",
                table: "Deals",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "ClientCompanyId",
                table: "Deals",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<bool>(
                name: "ProceedToAccount",
                table: "Deals",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DealContactPersons",
                columns: table => new
                {
                    DealId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContactPersonId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DealContactPersons", x => new { x.DealId, x.ContactPersonId });
                    table.ForeignKey(
                        name: "FK_DealContactPersons_ContactPersons_ContactPersonId",
                        column: x => x.ContactPersonId,
                        principalTable: "ContactPersons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DealContactPersons_Deals_DealId",
                        column: x => x.DealId,
                        principalTable: "Deals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DealContactPersons_ContactPersonId",
                table: "DealContactPersons",
                column: "ContactPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_ClientCompanies_ClientCompanyId",
                table: "Deals",
                column: "ClientCompanyId",
                principalTable: "ClientCompanies",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_Leads_LeadId",
                table: "Deals",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_Pipelines_PipelinesId",
                table: "Deals",
                column: "PipelinesId",
                principalTable: "Pipelines",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_Products_ProductId",
                table: "Deals",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Deals_ClientCompanies_ClientCompanyId",
                table: "Deals");

            migrationBuilder.DropForeignKey(
                name: "FK_Deals_Leads_LeadId",
                table: "Deals");

            migrationBuilder.DropForeignKey(
                name: "FK_Deals_Pipelines_PipelinesId",
                table: "Deals");

            migrationBuilder.DropForeignKey(
                name: "FK_Deals_Products_ProductId",
                table: "Deals");

            migrationBuilder.DropTable(
                name: "DealContactPersons");

            migrationBuilder.DropColumn(
                name: "ProceedToAccount",
                table: "Deals");

            migrationBuilder.AlterColumn<Guid>(
                name: "ProductId",
                table: "Deals",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "PipelinesId",
                table: "Deals",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "LeadId",
                table: "Deals",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "ClientCompanyId",
                table: "Deals",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_ClientCompanies_ClientCompanyId",
                table: "Deals",
                column: "ClientCompanyId",
                principalTable: "ClientCompanies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_Leads_LeadId",
                table: "Deals",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_Pipelines_PipelinesId",
                table: "Deals",
                column: "PipelinesId",
                principalTable: "Pipelines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Deals_Products_ProductId",
                table: "Deals",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
