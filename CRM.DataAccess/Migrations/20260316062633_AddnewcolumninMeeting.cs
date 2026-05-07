using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddnewcolumninMeeting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsReminderSet",
                table: "Tasks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReminderTime",
                table: "Tasks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ScheduledAt",
                table: "Notifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsReminderSet",
                table: "Meetings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReminderTime",
                table: "Meetings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsReminderSet",
                table: "Locations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReminderTime",
                table: "Locations",
                type: "timestamp with time zone",
                nullable: true);

            // =========================================================================
            // COMMENTED OUT: The database already has the UserCompanies table and indexes
            // =========================================================================
            
            // migrationBuilder.CreateTable(
            //     name: "UserCompanies",
            //     columns: table => new
            //     {
            //         Id = table.Column<Guid>(type: "uuid", nullable: false),
            //         UserId = table.Column<Guid>(type: "uuid", nullable: false),
            //         CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
            //         Role = table.Column<int>(type: "integer", nullable: false),
            //         IsDefault = table.Column<bool>(type: "boolean", nullable: false),
            //         DateAdded = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
            //         DateUpdated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            //         IsActive = table.Column<bool>(type: "boolean", nullable: false)
            //     },
            //     constraints: table =>
            //     {
            //         table.PrimaryKey("PK_UserCompanies", x => x.Id);
            //         table.ForeignKey(
            //             name: "FK_UserCompanies_Companies_CompanyId",
            //             column: x => x.CompanyId,
            //             principalTable: "Companies",
            //             principalColumn: "Id",
            //             onDelete: ReferentialAction.Cascade);
            //         table.ForeignKey(
            //             name: "FK_UserCompanies_Users_UserId",
            //             column: x => x.UserId,
            //             principalTable: "Users",
            //             principalColumn: "Id",
            //             onDelete: ReferentialAction.Cascade);
            //     });

            // migrationBuilder.CreateIndex(
            //     name: "IX_UserCompanies_CompanyId",
            //     table: "UserCompanies",
            //     column: "CompanyId");

            // migrationBuilder.CreateIndex(
            //     name: "IX_UserCompanies_UserId_CompanyId",
            //     table: "UserCompanies",
            //     columns: new[] { "UserId", "CompanyId" },
            //     unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // COMMENTED OUT: So we don't accidentally drop the table if you rollback
            // migrationBuilder.DropTable(
            //     name: "UserCompanies");

            migrationBuilder.DropColumn(
                name: "IsReminderSet",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "ReminderTime",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "ScheduledAt",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "IsReminderSet",
                table: "Meetings");

            migrationBuilder.DropColumn(
                name: "ReminderTime",
                table: "Meetings");

            migrationBuilder.DropColumn(
                name: "IsReminderSet",
                table: "Locations");

            migrationBuilder.DropColumn(
                name: "ReminderTime",
                table: "Locations");
        }
    }
}