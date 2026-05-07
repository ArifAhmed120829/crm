using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Locations_Leads_LeadId",
                table: "Locations");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Leads_LeadId",
                table: "Tasks");

            migrationBuilder.AlterColumn<Guid>(
                name: "LeadId",
                table: "Tasks",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "LeadId",
                table: "Locations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            // migrationBuilder.CreateTable(
            //     name: "EmailActivities",
            //     columns: table => new
            //     {
            //         Id = table.Column<Guid>(type: "uuid", nullable: false),
            //         LeadId = table.Column<Guid>(type: "uuid", nullable: false),
            //         Subject = table.Column<string>(type: "text", nullable: true),
            //         BodyHtml = table.Column<string>(type: "text", nullable: true),
            //         Recipients = table.Column<string>(type: "text", nullable: true),
            //         CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
            //         Serial = table.Column<int>(type: "integer", nullable: true),
            //         CreatedByUserId = table.Column<string>(type: "text", nullable: true),
            //         UpdatedByUserId = table.Column<string>(type: "text", nullable: true),
            //         IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
            //         DateAdded = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            //         DateDeleted = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            //         DateUpdated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            //         IsActive = table.Column<bool>(type: "boolean", nullable: false)
            //     },
            //     constraints: table =>
            //     {
            //         table.PrimaryKey("PK_EmailActivities", x => x.Id);
            //         table.ForeignKey(
            //             name: "FK_EmailActivities_Companies_CompanyId",
            //             column: x => x.CompanyId,
            //             principalTable: "Companies",
            //             principalColumn: "Id",
            //             onDelete: ReferentialAction.Cascade);
            //         table.ForeignKey(
            //             name: "FK_EmailActivities_Leads_LeadId",
            //             column: x => x.LeadId,
            //             principalTable: "Leads",
            //             principalColumn: "Id",
            //             onDelete: ReferentialAction.Cascade);
            //     });

            // migrationBuilder.CreateIndex(
            //     name: "IX_EmailActivities_CompanyId",
            //     table: "EmailActivities",
            //     column: "CompanyId");

            // migrationBuilder.CreateIndex(
            //     name: "IX_EmailActivities_LeadId",
            //     table: "EmailActivities",
            //     column: "LeadId");

            migrationBuilder.AddForeignKey(
                name: "FK_Locations_Leads_LeadId",
                table: "Locations",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Leads_LeadId",
                table: "Tasks",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Locations_Leads_LeadId",
                table: "Locations");

            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Leads_LeadId",
                table: "Tasks");

            migrationBuilder.DropTable(
                name: "EmailActivities");

            migrationBuilder.AlterColumn<Guid>(
                name: "LeadId",
                table: "Tasks",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "LeadId",
                table: "Locations",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddForeignKey(
                name: "FK_Locations_Leads_LeadId",
                table: "Locations",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Leads_LeadId",
                table: "Tasks",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id");
        }
    }
}
