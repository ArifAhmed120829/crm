using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class addNewTableCampaign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // migrationBuilder.CreateTable(
            //     name: "CampaignAssignments",
            //     columns: table => new
            //     {
            //         Id = table.Column<Guid>(type: "uuid", nullable: false),
            //         CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
            //         AssignedToUserId = table.Column<Guid>(type: "uuid", nullable: false),
            //         StartDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            //         EndDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
            //         Department = table.Column<string>(type: "text", nullable: true),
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
            //         table.PrimaryKey("PK_CampaignAssignments", x => x.Id);
            //         table.ForeignKey(
            //             name: "FK_CampaignAssignments_Campaigns_CampaignId",
            //             column: x => x.CampaignId,
            //             principalTable: "Campaigns",
            //             principalColumn: "Id",
            //             onDelete: ReferentialAction.Cascade);
            //         table.ForeignKey(
            //             name: "FK_CampaignAssignments_Companies_CompanyId",
            //             column: x => x.CompanyId,
            //             principalTable: "Companies",
            //             principalColumn: "Id",
            //             onDelete: ReferentialAction.Cascade);
            //         table.ForeignKey(
            //             name: "FK_CampaignAssignments_Users_AssignedToUserId",
            //             column: x => x.AssignedToUserId,
            //             principalTable: "Users",
            //             principalColumn: "Id",
            //             onDelete: ReferentialAction.Cascade);
            //     });

            // migrationBuilder.CreateIndex(
            //     name: "IX_CampaignAssignments_AssignedToUserId",
            //     table: "CampaignAssignments",
            //     column: "AssignedToUserId");

            // migrationBuilder.CreateIndex(
            //     name: "IX_CampaignAssignments_CampaignId",
            //     table: "CampaignAssignments",
            //     column: "CampaignId");

            // migrationBuilder.CreateIndex(
            //     name: "IX_CampaignAssignments_CompanyId",
            //     table: "CampaignAssignments",
            //     column: "CompanyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignAssignments");
        }
    }
}
