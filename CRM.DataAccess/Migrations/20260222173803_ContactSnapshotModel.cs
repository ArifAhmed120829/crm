using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class ContactSnapshotModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Step 1: Add new columns to ContactPersons table
            migrationBuilder.AddColumn<Guid>(
                name: "EntityId",
                table: "ContactPersons",
                type: "uuid",
                nullable: true); // Temporarily nullable for migration

            migrationBuilder.AddColumn<int>(
                name: "EntityType",
                table: "ContactPersons",
                type: "integer",
                nullable: true); // Temporarily nullable for migration

            // Step 2: Migrate data from LeadContactPersons junction table
            migrationBuilder.Sql(@"
                -- For each contact linked to leads, create copies if needed
                INSERT INTO ""ContactPersons"" (""Id"", ""EntityType"", ""EntityId"", ""Name"", ""Designation"", ""Email"", ""Phone"", ""IsActive"", ""IsDeleted"", ""DateAdded"", ""DateDeleted"")
                SELECT 
                    gen_random_uuid() as ""Id"",
                    1 as ""EntityType"", -- Lead = 1
                    lcp.""LeadId"" as ""EntityId"",
                    cp.""Name"",
                    cp.""Designation"",
                    cp.""Email"",
                    cp.""Phone"",
                    cp.""IsActive"",
                    cp.""IsDeleted"",
                    cp.""DateAdded"",
                    cp.""DateDeleted""
                FROM ""LeadContactPersons"" lcp
                INNER JOIN ""ContactPersons"" cp ON lcp.""ContactPersonId"" = cp.""Id""
                WHERE NOT EXISTS (
                    SELECT 1 FROM ""ContactPersons"" cp2 
                    WHERE cp2.""EntityType"" = 1 
                    AND cp2.""EntityId"" = lcp.""LeadId""
                    AND cp2.""Name"" = cp.""Name""
                );
                
                -- Update original contacts that are only linked to one lead
                UPDATE ""ContactPersons"" cp
                SET ""EntityType"" = 1, ""EntityId"" = lcp.""LeadId""
                FROM ""LeadContactPersons"" lcp
                WHERE cp.""Id"" = lcp.""ContactPersonId""
                AND cp.""EntityType"" IS NULL
                AND (SELECT COUNT(*) FROM ""LeadContactPersons"" WHERE ""ContactPersonId"" = cp.""Id"") = 1
                AND (SELECT COUNT(*) FROM ""DealContactPersons"" WHERE ""ContactPersonId"" = cp.""Id"") = 0;
            ");

            // Step 3: Migrate data from DealContactPersons junction table
            migrationBuilder.Sql(@"
                -- For each contact linked to deals, create copies if needed
                INSERT INTO ""ContactPersons"" (""Id"", ""EntityType"", ""EntityId"", ""Name"", ""Designation"", ""Email"", ""Phone"", ""IsActive"", ""IsDeleted"", ""DateAdded"", ""DateDeleted"")
                SELECT 
                    gen_random_uuid() as ""Id"",
                    2 as ""EntityType"", -- Deal = 2
                    dcp.""DealId"" as ""EntityId"",
                    cp.""Name"",
                    cp.""Designation"",
                    cp.""Email"",
                    cp.""Phone"",
                    cp.""IsActive"",
                    cp.""IsDeleted"",
                    cp.""DateAdded"",
                    cp.""DateDeleted""
                FROM ""DealContactPersons"" dcp
                INNER JOIN ""ContactPersons"" cp ON dcp.""ContactPersonId"" = cp.""Id""
                WHERE NOT EXISTS (
                    SELECT 1 FROM ""ContactPersons"" cp2 
                    WHERE cp2.""EntityType"" = 2 
                    AND cp2.""EntityId"" = dcp.""DealId""
                    AND cp2.""Name"" = cp.""Name""
                );
                
                -- Update original contacts that are only linked to one deal
                UPDATE ""ContactPersons"" cp
                SET ""EntityType"" = 2, ""EntityId"" = dcp.""DealId""
                FROM ""DealContactPersons"" dcp
                WHERE cp.""Id"" = dcp.""ContactPersonId""
                AND cp.""EntityType"" IS NULL
                AND (SELECT COUNT(*) FROM ""DealContactPersons"" WHERE ""ContactPersonId"" = cp.""Id"") = 1;
            ");

            // Step 4: Handle any orphaned contacts (not linked to any entity) - delete them
            migrationBuilder.Sql(@"
                DELETE FROM ""ContactPersons""
                WHERE ""EntityType"" IS NULL;
            ");

            // Step 5: Make EntityType and EntityId NOT NULL
            migrationBuilder.AlterColumn<int>(
                name: "EntityType",
                table: "ContactPersons",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "EntityId",
                table: "ContactPersons",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            // Step 6: Drop junction tables
            migrationBuilder.DropTable(
                name: "DealContactPersons");

            migrationBuilder.DropTable(
                name: "LeadContactPersons");

            // Step 7: Create indexes
            migrationBuilder.CreateIndex(
                name: "IX_ContactPersons_EntityType_EntityId",
                table: "ContactPersons",
                columns: new[] { "EntityType", "EntityId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Recreate junction tables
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
                name: "IX_DealContactPersons_ContactPersonId",
                table: "DealContactPersons",
                column: "ContactPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_LeadContactPersons_ContactPersonId",
                table: "LeadContactPersons",
                column: "ContactPersonId");

            // Drop indexes
            migrationBuilder.DropIndex(
                name: "IX_ContactPersons_EntityType_EntityId",
                table: "ContactPersons");

            // Drop columns
            migrationBuilder.DropColumn(
                name: "EntityId",
                table: "ContactPersons");

            migrationBuilder.DropColumn(
                name: "EntityType",
                table: "ContactPersons");
        }
    }
}
