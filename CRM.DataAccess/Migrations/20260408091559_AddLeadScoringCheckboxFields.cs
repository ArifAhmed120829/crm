using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddLeadScoringCheckboxFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Band",
                table: "Personas",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "BehavioralScore",
                table: "Personas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FirmographicScore",
                table: "Personas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "GeographyScore",
                table: "Personas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "HasBudgetConfirmed",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasDecisionMakerRole",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasDemoAttended",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasEmailEngagement",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasEmailReply",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasExecutiveRole",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasIntentSignal",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasManagerRole",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasPricingPageVisit",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasProductPageVisit",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "IndustryFitScore",
                table: "Personas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsLargeCompany",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsMediumCompany",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSmallCompany",
                table: "Personas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastScoreCalculatedAt",
                table: "Personas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TotalScore",
                table: "Personas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "BehavioralScore",
                table: "Leads",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FirmographicScore",
                table: "Leads",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "GeographyScore",
                table: "Leads",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "HasBudgetConfirmed",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasDecisionMakerRole",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasDemoAttended",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasEmailEngagement",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasEmailReply",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasExecutiveRole",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasIntentSignal",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasManagerRole",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasPricingPageVisit",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasProductPageVisit",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "IndustryFitScore",
                table: "Leads",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsLargeCompany",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsMediumCompany",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSmallCompany",
                table: "Leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastScoreCalculatedAt",
                table: "Leads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LeadScoreBand",
                table: "Leads",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "TotalLeadScore",
                table: "Leads",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "CompanyFirmographicProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleDecisionPower = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    RoleScore = table.Column<int>(type: "integer", nullable: false),
                    CompanySizeCategory = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CompanySizeScore = table.Column<int>(type: "integer", nullable: false),
                    IndustryFitScore = table.Column<int>(type: "integer", nullable: false),
                    IndustryCategory = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    GeographyScore = table.Column<int>(type: "integer", nullable: false),
                    GeographyRegion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    HasBudgetConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    BudgetScore = table.Column<int>(type: "integer", nullable: false),
                    BudgetMetadata = table.Column<string>(type: "jsonb", nullable: true),
                    TotalFirmographicScore = table.Column<int>(type: "integer", nullable: false),
                    LastUpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Serial = table.Column<int>(type: "integer", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DateAdded = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateDeleted = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateUpdated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyFirmographicProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompanyFirmographicProfiles_ClientCompanies_ClientCompanyId",
                        column: x => x.ClientCompanyId,
                        principalTable: "ClientCompanies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CompanyFirmographicProfiles_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IndustryICPMappings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    IndustryName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FitScore = table.Column<int>(type: "integer", nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Serial = table.Column<int>(type: "integer", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DateAdded = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateDeleted = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateUpdated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IndustryICPMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IndustryICPMappings_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LeadBehavioralSignals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                    SignalType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SignalValue = table.Column<int>(type: "integer", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Metadata = table.Column<string>(type: "jsonb", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Serial = table.Column<int>(type: "integer", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DateAdded = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateDeleted = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateUpdated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadBehavioralSignals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeadBehavioralSignals_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LeadBehavioralSignals_Leads_LeadId",
                        column: x => x.LeadId,
                        principalTable: "Leads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LeadScoreHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FirmographicScore = table.Column<int>(type: "integer", nullable: false),
                    RawBehavioralScore = table.Column<int>(type: "integer", nullable: false),
                    DecayedBehavioralScore = table.Column<decimal>(type: "numeric", nullable: false),
                    TotalScore = table.Column<decimal>(type: "numeric", nullable: false),
                    Band = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ScoreVelocity = table.Column<decimal>(type: "numeric", nullable: true),
                    WeeksSinceLastEngagement = table.Column<int>(type: "integer", nullable: false),
                    CalculatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CalculationTrigger = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadScoreHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeadScoreHistories_Leads_LeadId",
                        column: x => x.LeadId,
                        principalTable: "Leads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LeadScores",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                    FirmographicScore = table.Column<int>(type: "integer", nullable: false),
                    RawBehavioralScore = table.Column<int>(type: "integer", nullable: false),
                    DecayedBehavioralScore = table.Column<decimal>(type: "numeric", nullable: false),
                    TotalScore = table.Column<decimal>(type: "numeric", nullable: false),
                    Band = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    FirstTouchDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastEngagementDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecayConstant = table.Column<decimal>(type: "numeric", nullable: false),
                    WeeksSinceLastEngagement = table.Column<int>(type: "integer", nullable: false),
                    ScoreVelocity = table.Column<decimal>(type: "numeric", nullable: true),
                    PreviousTotalScore = table.Column<decimal>(type: "numeric", nullable: true),
                    LastCalculatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Serial = table.Column<int>(type: "integer", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DateAdded = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateDeleted = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateUpdated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadScores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeadScores_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LeadScores_Leads_LeadId",
                        column: x => x.LeadId,
                        principalTable: "Leads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LeadScoringConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConfigKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ConfigValue = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    DataType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Serial = table.Column<int>(type: "integer", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DateAdded = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateDeleted = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateUpdated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadScoringConfigurations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeadScoringConfigurations_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RoleDecisionPowerMappings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Designation = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DecisionPowerLevel = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Score = table.Column<int>(type: "integer", nullable: false),
                    Description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Serial = table.Column<int>(type: "integer", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "text", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DateAdded = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateDeleted = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateUpdated = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleDecisionPowerMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoleDecisionPowerMappings_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyFirmographicProfiles_ClientCompanyId",
                table: "CompanyFirmographicProfiles",
                column: "ClientCompanyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompanyFirmographicProfiles_CompanyId",
                table: "CompanyFirmographicProfiles",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_IndustryICPMappings_CompanyId",
                table: "IndustryICPMappings",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_IndustryICPMappings_FitScore",
                table: "IndustryICPMappings",
                column: "FitScore");

            migrationBuilder.CreateIndex(
                name: "IX_IndustryICPMappings_IndustryName_CompanyId",
                table: "IndustryICPMappings",
                columns: new[] { "IndustryName", "CompanyId" });

            migrationBuilder.CreateIndex(
                name: "IX_LeadBehavioralSignals_CompanyId_SignalType",
                table: "LeadBehavioralSignals",
                columns: new[] { "CompanyId", "SignalType" });

            migrationBuilder.CreateIndex(
                name: "IX_LeadBehavioralSignals_LeadId_OccurredAt",
                table: "LeadBehavioralSignals",
                columns: new[] { "LeadId", "OccurredAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_LeadBehavioralSignals_SignalType",
                table: "LeadBehavioralSignals",
                column: "SignalType");

            migrationBuilder.CreateIndex(
                name: "IX_LeadScoreHistories_CompanyId",
                table: "LeadScoreHistories",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_LeadScoreHistories_LeadId_CalculatedAt",
                table: "LeadScoreHistories",
                columns: new[] { "LeadId", "CalculatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_LeadScores_Band",
                table: "LeadScores",
                column: "Band");

            migrationBuilder.CreateIndex(
                name: "IX_LeadScores_CompanyId_Band",
                table: "LeadScores",
                columns: new[] { "CompanyId", "Band" });

            migrationBuilder.CreateIndex(
                name: "IX_LeadScores_LeadId",
                table: "LeadScores",
                column: "LeadId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LeadScores_TotalScore",
                table: "LeadScores",
                column: "TotalScore",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_LeadScoringConfigurations_Category",
                table: "LeadScoringConfigurations",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_LeadScoringConfigurations_CompanyId",
                table: "LeadScoringConfigurations",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_LeadScoringConfigurations_ConfigKey_CompanyId",
                table: "LeadScoringConfigurations",
                columns: new[] { "ConfigKey", "CompanyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleDecisionPowerMappings_CompanyId",
                table: "RoleDecisionPowerMappings",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleDecisionPowerMappings_DecisionPowerLevel",
                table: "RoleDecisionPowerMappings",
                column: "DecisionPowerLevel");

            migrationBuilder.CreateIndex(
                name: "IX_RoleDecisionPowerMappings_Designation_CompanyId",
                table: "RoleDecisionPowerMappings",
                columns: new[] { "Designation", "CompanyId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompanyFirmographicProfiles");

            migrationBuilder.DropTable(
                name: "IndustryICPMappings");

            migrationBuilder.DropTable(
                name: "LeadBehavioralSignals");

            migrationBuilder.DropTable(
                name: "LeadScoreHistories");

            migrationBuilder.DropTable(
                name: "LeadScores");

            migrationBuilder.DropTable(
                name: "LeadScoringConfigurations");

            migrationBuilder.DropTable(
                name: "RoleDecisionPowerMappings");

            migrationBuilder.DropColumn(
                name: "Band",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "BehavioralScore",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "FirmographicScore",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "GeographyScore",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasBudgetConfirmed",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasDecisionMakerRole",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasDemoAttended",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasEmailEngagement",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasEmailReply",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasExecutiveRole",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasIntentSignal",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasManagerRole",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasPricingPageVisit",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "HasProductPageVisit",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "IndustryFitScore",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "IsLargeCompany",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "IsMediumCompany",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "IsSmallCompany",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "LastScoreCalculatedAt",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "TotalScore",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "BehavioralScore",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "FirmographicScore",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "GeographyScore",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasBudgetConfirmed",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasDecisionMakerRole",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasDemoAttended",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasEmailEngagement",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasEmailReply",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasExecutiveRole",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasIntentSignal",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasManagerRole",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasPricingPageVisit",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "HasProductPageVisit",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "IndustryFitScore",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "IsLargeCompany",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "IsMediumCompany",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "IsSmallCompany",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "LastScoreCalculatedAt",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "LeadScoreBand",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "TotalLeadScore",
                table: "Leads");
        }
    }
}
