using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260426000000_AddCcRecipientsToEmailActivity")]
    public partial class AddCcRecipientsToEmailActivity : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Column might already exist if it was added manually.
            migrationBuilder.Sql("""
                ALTER TABLE "EmailActivities"
                ADD COLUMN IF NOT EXISTS "CcRecipients" text;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "EmailActivities"
                DROP COLUMN IF EXISTS "CcRecipients";
                """);
        }
    }
}

