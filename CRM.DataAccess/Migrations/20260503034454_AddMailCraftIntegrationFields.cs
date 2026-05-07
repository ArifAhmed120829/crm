using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddMailCraftIntegrationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Only add columns that don't already exist
            // ClickedAt and OpenedAt already exist in the database
            
            migrationBuilder.AddColumn<int>(
                name: "ClickCount",
                table: "EmailActivities",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeliveredAt",
                table: "EmailActivities",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsReply",
                table: "EmailActivities",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MailCraftCampaignId",
                table: "EmailActivities",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MailCraftReplyId",
                table: "EmailActivities",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OpenCount",
                table: "EmailActivities",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Create indexes for performance
            migrationBuilder.CreateIndex(
                name: "IX_EmailActivities_MailCraftCampaignId",
                table: "EmailActivities",
                column: "MailCraftCampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_EmailActivities_MailCraftReplyId",
                table: "EmailActivities",
                column: "MailCraftReplyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Drop indexes
            migrationBuilder.DropIndex(
                name: "IX_EmailActivities_MailCraftCampaignId",
                table: "EmailActivities");

            migrationBuilder.DropIndex(
                name: "IX_EmailActivities_MailCraftReplyId",
                table: "EmailActivities");

            // Drop only the columns we added
            migrationBuilder.DropColumn(
                name: "ClickCount",
                table: "EmailActivities");

            migrationBuilder.DropColumn(
                name: "DeliveredAt",
                table: "EmailActivities");

            migrationBuilder.DropColumn(
                name: "IsReply",
                table: "EmailActivities");

            migrationBuilder.DropColumn(
                name: "MailCraftCampaignId",
                table: "EmailActivities");

            migrationBuilder.DropColumn(
                name: "MailCraftReplyId",
                table: "EmailActivities");

            migrationBuilder.DropColumn(
                name: "OpenCount",
                table: "EmailActivities");
        }
    }
}
