using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class UpdatedModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Check and drop foreign keys only if they exist
            migrationBuilder.Sql(@"
                DO $$ 
                BEGIN
                    IF EXISTS (SELECT 1 FROM information_schema.table_constraints 
                              WHERE constraint_name = 'FK_ClientCompanies_Companies_CompanyId' 
                              AND table_name = 'ClientCompanies') THEN
                        ALTER TABLE ""ClientCompanies"" DROP CONSTRAINT ""FK_ClientCompanies_Companies_CompanyId"";
                    END IF;
                    
                    IF EXISTS (SELECT 1 FROM information_schema.table_constraints 
                              WHERE constraint_name = 'FK_ContactPersons_Accounts_AccountId' 
                              AND table_name = 'ContactPersons') THEN
                        ALTER TABLE ""ContactPersons"" DROP CONSTRAINT ""FK_ContactPersons_Accounts_AccountId"";
                    END IF;
                    
                    IF EXISTS (SELECT 1 FROM information_schema.table_constraints 
                              WHERE constraint_name = 'FK_ContactPersons_Deals_DealId' 
                              AND table_name = 'ContactPersons') THEN
                        ALTER TABLE ""ContactPersons"" DROP CONSTRAINT ""FK_ContactPersons_Deals_DealId"";
                    END IF;
                    
                    IF EXISTS (SELECT 1 FROM information_schema.table_constraints 
                              WHERE constraint_name = 'FK_ContactPersons_Leads_LeadId' 
                              AND table_name = 'ContactPersons') THEN
                        ALTER TABLE ""ContactPersons"" DROP CONSTRAINT ""FK_ContactPersons_Leads_LeadId"";
                    END IF;
                END $$;
            ");

            // Drop indexes if they exist
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_ContactPersons_AccountId"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_ContactPersons_DealId"";");
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_ContactPersons_LeadId"";");

            // Drop columns if they exist
            migrationBuilder.Sql(@"
                DO $$ 
                BEGIN
                    IF EXISTS (SELECT 1 FROM information_schema.columns 
                              WHERE table_name = 'ContactPersons' AND column_name = 'AccountId') THEN
                        ALTER TABLE ""ContactPersons"" DROP COLUMN ""AccountId"";
                    END IF;
                    
                    IF EXISTS (SELECT 1 FROM information_schema.columns 
                              WHERE table_name = 'ContactPersons' AND column_name = 'DealId') THEN
                        ALTER TABLE ""ContactPersons"" DROP COLUMN ""DealId"";
                    END IF;
                    
                    IF EXISTS (SELECT 1 FROM information_schema.columns 
                              WHERE table_name = 'ContactPersons' AND column_name = 'LeadId') THEN
                        ALTER TABLE ""ContactPersons"" DROP COLUMN ""LeadId"";
                    END IF;
                END $$;
            ");

            migrationBuilder.Sql(@"
                DO $$ 
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM information_schema.columns 
                                  WHERE table_name = 'Users' AND column_name = 'LastLoginDate') THEN
                        ALTER TABLE ""Users"" ADD ""LastLoginDate"" timestamp with time zone;
                    END IF;
                END $$;
            ");

            migrationBuilder.Sql(@"
                DO $$ 
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM information_schema.columns 
                                  WHERE table_name = 'Users' AND column_name = 'PasswordHash') THEN
                        ALTER TABLE ""Users"" ADD ""PasswordHash"" text;
                    END IF;
                END $$;
            ");

            migrationBuilder.Sql(@"
                DO $$ 
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM information_schema.columns 
                                  WHERE table_name = 'Users' AND column_name = 'Zone') THEN
                        ALTER TABLE ""Users"" ADD ""Zone"" text;
                    END IF;
                END $$;
            ");

            // Convert CompType from integer to jsonb with proper casting
            migrationBuilder.Sql(@"
                DO $$ 
                BEGIN
                    IF EXISTS (SELECT 1 FROM information_schema.columns 
                              WHERE table_name = 'ClientCompanies' AND column_name = 'CompType' 
                              AND data_type = 'integer') THEN
                        ALTER TABLE ""ClientCompanies"" ALTER COLUMN ""CompType"" TYPE jsonb USING 
                            CASE 
                                WHEN ""CompType"" IS NULL THEN NULL
                                ELSE to_jsonb(""CompType"")
                            END;
                    END IF;
                END $$;
            ");

            migrationBuilder.Sql(@"
                DO $$ 
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM information_schema.columns 
                                  WHERE table_name = 'ClientCompanies' AND column_name = 'LogoPath') THEN
                        ALTER TABLE ""ClientCompanies"" ADD ""LogoPath"" text;
                    END IF;
                END $$;
            ");

            migrationBuilder.Sql(@"
                DO $$ 
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM information_schema.tables 
                                  WHERE table_name = 'Communications') THEN
                        CREATE TABLE ""Communications"" (
                            ""Id"" uuid NOT NULL,
                            ""Name"" text NOT NULL,
                            ""IsActive"" boolean NOT NULL,
                            ""CompanyId"" uuid NOT NULL,
                            ""Serial"" integer,
                            ""CreatedByUserId"" text,
                            ""UpdatedByUserId"" text,
                            ""IsDeleted"" boolean NOT NULL,
                            ""DateAdded"" timestamp with time zone,
                            ""DateDeleted"" timestamp with time zone,
                            ""DateUpdated"" timestamp with time zone,
                            CONSTRAINT ""PK_Communications"" PRIMARY KEY (""Id""),
                            CONSTRAINT ""FK_Communications_Companies_CompanyId"" FOREIGN KEY (""CompanyId"") REFERENCES ""Companies"" (""Id"") ON DELETE CASCADE
                        );
                        
                        CREATE INDEX ""IX_Communications_CompanyId"" ON ""Communications"" (""CompanyId"");
                    END IF;
                END $$;
            ");

            migrationBuilder.AddForeignKey(
                name: "FK_ClientCompanies_Companies_CompanyId",
                table: "ClientCompanies",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ClientCompanies_Companies_CompanyId",
                table: "ClientCompanies");

            migrationBuilder.DropTable(
                name: "Communications");

            migrationBuilder.DropColumn(
                name: "LastLoginDate",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PasswordHash",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Zone",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LogoPath",
                table: "ClientCompanies");

            migrationBuilder.AddColumn<Guid>(
                name: "AccountId",
                table: "ContactPersons",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DealId",
                table: "ContactPersons",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LeadId",
                table: "ContactPersons",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CompType",
                table: "ClientCompanies",
                type: "integer",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContactPersons_AccountId",
                table: "ContactPersons",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ContactPersons_DealId",
                table: "ContactPersons",
                column: "DealId");

            migrationBuilder.CreateIndex(
                name: "IX_ContactPersons_LeadId",
                table: "ContactPersons",
                column: "LeadId");

            migrationBuilder.AddForeignKey(
                name: "FK_ClientCompanies_Companies_CompanyId",
                table: "ClientCompanies",
                column: "CompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ContactPersons_Accounts_AccountId",
                table: "ContactPersons",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ContactPersons_Deals_DealId",
                table: "ContactPersons",
                column: "DealId",
                principalTable: "Deals",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ContactPersons_Leads_LeadId",
                table: "ContactPersons",
                column: "LeadId",
                principalTable: "Leads",
                principalColumn: "Id");
        }
    }
}
