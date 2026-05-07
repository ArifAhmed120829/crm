using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddRelationsForTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LocationId",
                table: "Tags",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MeetingId",
                table: "Tags",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "NewTaskId",
                table: "Tags",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tags_LocationId",
                table: "Tags",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_MeetingId",
                table: "Tags",
                column: "MeetingId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_NewTaskId",
                table: "Tags",
                column: "NewTaskId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tags_Locations_LocationId",
                table: "Tags",
                column: "LocationId",
                principalTable: "Locations",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Tags_Meetings_MeetingId",
                table: "Tags",
                column: "MeetingId",
                principalTable: "Meetings",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Tags_Tasks_NewTaskId",
                table: "Tags",
                column: "NewTaskId",
                principalTable: "Tasks",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tags_Locations_LocationId",
                table: "Tags");

            migrationBuilder.DropForeignKey(
                name: "FK_Tags_Meetings_MeetingId",
                table: "Tags");

            migrationBuilder.DropForeignKey(
                name: "FK_Tags_Tasks_NewTaskId",
                table: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_Tags_LocationId",
                table: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_Tags_MeetingId",
                table: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_Tags_NewTaskId",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "LocationId",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "MeetingId",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "NewTaskId",
                table: "Tags");
        }
    }
}
