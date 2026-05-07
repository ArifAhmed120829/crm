using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddContactPersontoActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ContactPersonId",
                table: "Tasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPersonName",
                table: "Tasks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ContactPersonId",
                table: "Meetings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPersonName",
                table: "Meetings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ContactPersonId",
                table: "Locations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPersonName",
                table: "Locations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ContactPersonId",
                table: "Calls",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPersonName",
                table: "Calls",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContactPersonId",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "ContactPersonName",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "ContactPersonId",
                table: "Meetings");

            migrationBuilder.DropColumn(
                name: "ContactPersonName",
                table: "Meetings");

            migrationBuilder.DropColumn(
                name: "ContactPersonId",
                table: "Locations");

            migrationBuilder.DropColumn(
                name: "ContactPersonName",
                table: "Locations");

            migrationBuilder.DropColumn(
                name: "ContactPersonId",
                table: "Calls");

            migrationBuilder.DropColumn(
                name: "ContactPersonName",
                table: "Calls");
        }
    }
}
