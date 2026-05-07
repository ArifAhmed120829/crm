using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddApprovalStatusToBaseMix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE \"Zones\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"WhyQuestions\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Variables\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Users\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Tasks\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Tags\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"StageApprovalRequests\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"SpinSellings\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"RoleDecisionPowerMappings\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ProposalDocuments\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ProductWhyQuestionTemplates\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ProductSubModules\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ProductSpinSellingTemplates\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ProductScoringCriteria\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Products\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ProductMeddicTemplates\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ProductBantTemplates\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ProductAnumTemplates\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"PreScanLeads\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"PreScanLeadAssignments\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Pipelines\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Personas\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Notifications\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Meetings\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Meddics\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Locations\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"LeadShares\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"LeadScoringConfigurations\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"LeadScores\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Leads\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"LeadBehavioralSignals\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"IndustryICPMappings\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"FrustrationItems\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"FrustrationGroups\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Folders\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"FileNotifications\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Events\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"EmailActivities\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Documents\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Designations\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Departments\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Deals\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"CompanyFirmographicProfiles\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Communications\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Closeds\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ClientCompanies\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Campaigns\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"CampaignQuestions\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"CampaignAssignments\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Calls\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Bants\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Areas\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Anums\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ActivityTemplateTags\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ActivityTemplates\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"ActivityTemplateItems\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");

            migrationBuilder.Sql("ALTER TABLE \"Accounts\" ADD COLUMN IF NOT EXISTS \"ApprovalStatus\" text;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Zones");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "WhyQuestions");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Variables");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "StageApprovalRequests");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "SpinSellings");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "RoleDecisionPowerMappings");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ProposalDocuments");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ProductWhyQuestionTemplates");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ProductSubModules");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ProductSpinSellingTemplates");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ProductScoringCriteria");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ProductMeddicTemplates");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ProductBantTemplates");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ProductAnumTemplates");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "PreScanLeads");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "PreScanLeadAssignments");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Pipelines");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Meetings");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Meddics");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Locations");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "LeadShares");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "LeadScoringConfigurations");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "LeadScores");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "LeadBehavioralSignals");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "IndustryICPMappings");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "FrustrationItems");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "FrustrationGroups");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Folders");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "FileNotifications");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "EmailActivities");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Designations");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Deals");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "CompanyFirmographicProfiles");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Communications");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Closeds");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ClientCompanies");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "CampaignQuestions");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "CampaignAssignments");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Calls");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Bants");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Areas");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Anums");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ActivityTemplateTags");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ActivityTemplates");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "ActivityTemplateItems");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Accounts");
        }
    }
}
