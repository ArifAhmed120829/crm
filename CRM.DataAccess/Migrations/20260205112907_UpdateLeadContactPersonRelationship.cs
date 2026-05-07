using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class UpdateLeadContactPersonRelationship : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LeadContactPersonId",
                table: "Leads");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "WhyQuestions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "WhyQuestions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubCategory",
                table: "WhyQuestions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Meddics",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "Meddics",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubCategory",
                table: "Meddics",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateAdded",
                table: "ContactPersons",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "ContactPersons",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "ContactPersons",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "ContactPersons",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LeadContactPersons",
                columns: table => new
                {
                    LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContactPersonId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadContactPersons", x => new { x.LeadId, x.ContactPersonId });
                    table.ForeignKey(
                        name: "FK_LeadContactPersons_ContactPersons_ContactPersonId",
                        column: x => x.ContactPersonId,
                        principalTable: "ContactPersons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LeadContactPersons_Leads_LeadId",
                        column: x => x.LeadId,
                        principalTable: "Leads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WhyQuestions_LeadId",
                table: "WhyQuestions",
                column: "LeadId");

            migrationBuilder.CreateIndex(
                name: "IX_Meddics_LeadId",
                table: "Meddics",
                column: "LeadId");

            migrationBuilder.CreateIndex(
                name: "IX_LeadContactPersons_ContactPersonId",
                table: "LeadContactPersons",
                column: "ContactPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_Meddics_Leads_LeadId",
                table: "Meddics",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WhyQuestions_Leads_LeadId",
                table: "WhyQuestions",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Meddics_Leads_LeadId",
                table: "Meddics");

            migrationBuilder.DropForeignKey(
                name: "FK_WhyQuestions_Leads_LeadId",
                table: "WhyQuestions");

            migrationBuilder.DropTable(
                name: "LeadContactPersons");

            migrationBuilder.DropIndex(
                name: "IX_WhyQuestions_LeadId",
                table: "WhyQuestions");

            migrationBuilder.DropIndex(
                name: "IX_Meddics_LeadId",
                table: "Meddics");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "WhyQuestions");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "WhyQuestions");

            migrationBuilder.DropColumn(
                name: "SubCategory",
                table: "WhyQuestions");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "Meddics");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "Meddics");

            migrationBuilder.DropColumn(
                name: "SubCategory",
                table: "Meddics");

            migrationBuilder.DropColumn(
                name: "DateAdded",
                table: "ContactPersons");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "ContactPersons");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "ContactPersons");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "ContactPersons");

            migrationBuilder.AddColumn<string>(
                name: "LeadContactPersonId",
                table: "Leads",
                type: "jsonb",
                nullable: true);
        }
    }
}
