using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class FixEmailActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // migrationBuilder.AddColumn<DateTime>(
            //     name: "ExpiresAt",
            //     table: "FileShares",
            //     type: "timestamp with time zone",
            //     nullable: true);

            // migrationBuilder.AddColumn<bool>(
            //     name: "IsViewed",
            //     table: "FileShares",
            //     type: "boolean",
            //     nullable: false,
            //     defaultValue: false);

            // migrationBuilder.AddColumn<bool>(
            //     name: "NoExpiry",
            //     table: "FileShares",
            //     type: "boolean",
            //     nullable: false,
            //     defaultValue: false);

            // migrationBuilder.AddColumn<DateTime>(
            //     name: "ViewedAt",
            //     table: "FileShares",
            //     type: "timestamp with time zone",
            //     nullable: true);

            // migrationBuilder.AddColumn<bool>(
            //     name: "NoExpiry",
            //     table: "ExternalShares",
            //     type: "boolean",
            //     nullable: false,
            //     defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // migrationBuilder.DropColumn(
            //     name: "ExpiresAt",
            //     table: "FileShares");

            // migrationBuilder.DropColumn(
            //     name: "IsViewed",
            //     table: "FileShares");

            // migrationBuilder.DropColumn(
            //     name: "NoExpiry",
            //     table: "FileShares");

            // migrationBuilder.DropColumn(
            //     name: "ViewedAt",
            //     table: "FileShares");

            // migrationBuilder.DropColumn(
            //     name: "NoExpiry",
            //     table: "ExternalShares");
        }
    }
}
