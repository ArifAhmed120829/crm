using Microsoft.EntityFrameworkCore;
using CRM.Core.Models;

namespace CRM.DataAccess.Data
{
    /// <summary>
    /// Application DbContext for Entity Framework Core
    /// </summary>
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        // Define DbSets for all your models
        public DbSet<Account> Accounts { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Company> Companies { get; set; }
        public DbSet<Lead> Leads { get; set; }
        public DbSet<LeadShare> LeadShares { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<ProposalDocument> ProposalDocuments { get; set; }
        public DbSet<Deal> Deals { get; set; }
        public DbSet<Campaign> Campaigns { get; set; }
        public DbSet<NotificationLog> NotificationLogs { get; set; }
        public DbSet<ContactPerson> ContactPersons { get; set; }
        public DbSet<LeadProduct> LeadProducts { get; set; }
        public DbSet<ClientCompany> ClientCompanies { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<ProductSubModule> ProductSubModules { get; set; }
        public DbSet<Pipeline> Pipelines { get; set; }
        public DbSet<NewTask> Tasks { get; set; }
        public DbSet<Meeting> Meetings { get; set; }
        public DbSet<Call> Calls { get; set; }
        public DbSet<Event> Events { get; set; }
        public DbSet<Document> Documents { get; set; }
        public DbSet<Location> Locations { get; set; }
        public DbSet<Persona> Personas { get; set; }
        public DbSet<FrustrationGroup> FrustrationGroups { get; set; }
        public DbSet<FrustrationItem> FrustrationItems { get; set; }
        public DbSet<Meddic> Meddics { get; set; }
        public DbSet<CampaignQuestions> CampaignQuestions { get; set; }
        public DbSet<WhyQuestions> WhyQuestions { get; set; }
        public DbSet<Bant> Bants { get; set; }
        public DbSet<Anum> Anums { get; set; }
        public DbSet<SpinSelling> SpinSellings { get; set; }
        public DbSet<Variable> Variables { get; set; }
        public DbSet<Closed> Closeds { get; set; }
        public DbSet<UserTableFilter> UserTableFilters { get; set; }
        public DbSet<PreScanLead> PreScanLeads { get; set; }
        public DbSet<Communication> Communications { get; set; }
        public DbSet<EmailActivity> EmailActivities { get; set; }
        public DbSet<ActivityTemplate> ActivityTemplates { get; set; }
        public DbSet<ActivityTemplateItem> ActivityTemplateItems { get; set; }
        public DbSet<ActivityTemplateTag> ActivityTemplateTags { get; set; }
        public DbSet<ProductScoringCriteria> ProductScoringCriteria { get; set; }
        public DbSet<CampaignAssignment> CampaignAssignments { get; set; }
        public DbSet<PreScanLeadAssignment> PreScanLeadAssignments { get; set; }
        public DbSet<ProductMeddicTemplate> ProductMeddicTemplates { get; set; }
        public DbSet<ProductBantTemplate> ProductBantTemplates { get; set; }
        public DbSet<ProductAnumTemplate> ProductAnumTemplates { get; set; }
        public DbSet<ProductSpinSellingTemplate> ProductSpinSellingTemplates { get; set; }
        public DbSet<ProductWhyQuestionTemplate> ProductWhyQuestionTemplates { get; set; }
        public DbSet<Zone> Zones { get; set; }
        public DbSet<Area> Areas { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<Designation> Designations { get; set; }
        public DbSet<Tag> Tags { get; set; }
        public DbSet<UserCompany> UserCompanies { get; set; }
        public DbSet<ActivityComment> ActivityComments { get; set; }
        public DbSet<LeadStageHistory> LeadStageHistories { get; set; }
        public DbSet<ActivityParticipant> ActivityParticipants { get; set; }
        public DbSet<EmailLog> EmailLogs { get; set; }
        public DbSet<ActivityHistory> ActivityHistories { get; set; }
        public DbSet<UserActivityLog> UserActivityLogs { get; set; }
        public DbSet<StageApprovalRequest> StageApprovalRequests { get; set; }

        // File Management Module DbSets
        public DbSet<Folder> Folders { get; set; }
        public DbSet<FolderMember> FolderMembers { get; set; }
        public DbSet<FileEntity> Files { get; set; }
        public DbSet<FilePermission> FilePermissions { get; set; }
        public DbSet<FileShareEntity> FileShares { get; set; }
        public DbSet<FileLog> FileLogs { get; set; }
        public DbSet<FileNotification> FileNotifications { get; set; }
        public DbSet<EncryptionKey> EncryptionKeys { get; set; }
        public DbSet<SecurityLog> SecurityLogs { get; set; }
        public DbSet<ExternalShareEntity> ExternalShares { get; set; }

        public DbSet<ManagerSdrAssignment> ManagerSdrAssignments { get; set; }

        // Lead Scoring System
        public DbSet<LeadScore> LeadScores { get; set; }
        public DbSet<LeadScoreHistory> LeadScoreHistories { get; set; }
        public DbSet<LeadBehavioralSignal> LeadBehavioralSignals { get; set; }
        public DbSet<CompanyFirmographicProfile> CompanyFirmographicProfiles { get; set; }
        public DbSet<LeadScoringConfiguration> LeadScoringConfigurations { get; set; }
        public DbSet<RoleDecisionPowerMapping> RoleDecisionPowerMappings { get; set; }
        public DbSet<IndustryICPMapping> IndustryICPMappings { get; set; }
        
        public DbSet<SystemIssue> SystemIssues { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure One-to-Many relationship between Lead and ContactPerson
            modelBuilder.Entity<ContactPerson>()
                .HasIndex(cp => new { cp.EntityType, cp.EntityId })
                .HasDatabaseName("IX_ContactPersons_EntityType_EntityId");

            // Configure ClientCompany to make CompanyId optional
            modelBuilder.Entity<ClientCompany>()
                .HasOne(c => c.Company)
                .WithMany()
                .HasForeignKey(c => c.CompanyId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            // Configure jsonb columns for ClientCompany
            // Mark them as jsonb type so Npgsql handles them correctly
            modelBuilder.Entity<ClientCompany>()
                .Property(c => c.CompType)
                .HasColumnType("jsonb");

            modelBuilder.Entity<ClientCompany>()
                .Property(c => c.CoreValues)
                .HasColumnType("jsonb");

            modelBuilder.Entity<ClientCompany>()
                .Property(c => c.SocialLinks)
                .HasColumnType("jsonb");

            // Configure Many-to-Many relationship between Deal and ContactPerson
            modelBuilder.Entity<Deal>()
                .HasMany(d => d.ContactPersons)
                .WithMany()
                .UsingEntity<Dictionary<string, object>>(
                    "DealContactPerson",
                    j => j.HasOne<ContactPerson>().WithMany().HasForeignKey("ContactPersonId"),
                    j => j.HasOne<Deal>().WithMany().HasForeignKey("DealId"),
                    j =>
                    {
                        j.HasKey("DealId", "ContactPersonId");
                        j.ToTable("DealContactPersons");
                    });
            // Global query filter to exclude soft-deleted contacts
            modelBuilder.Entity<ContactPerson>()
                .HasQueryFilter(cp => !cp.IsDeleted);

            // Configure One-to-Many relationship between Lead and Deal
            modelBuilder.Entity<Deal>()
                .HasOne(d => d.Lead)
                .WithMany()
                .HasForeignKey(d => d.LeadId)
                .OnDelete(DeleteBehavior.SetNull);

            // Configure One-to-Many relationships for MEDDIC and WHY questions
            modelBuilder.Entity<Meddic>()
                .HasOne(m => m.Lead)
                .WithMany(l => l.MeddicQuestions)
                .HasForeignKey(m => m.LeadId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<WhyQuestions>()
                .HasOne(w => w.Lead)
                .WithMany(l => l.WhyQuestions)
                .HasForeignKey(w => w.LeadId)
                .OnDelete(DeleteBehavior.Cascade);

            // Configure Zone and Area as global entities (CompanyId is nullable)
            modelBuilder.Entity<Zone>()
                .Ignore(z => z.Company);

            modelBuilder.Entity<Area>()
                .Ignore(a => a.Company);

            modelBuilder.Entity<Area>()
                .HasOne(a => a.Zone)
                .WithMany(z => z.Areas)
                .HasForeignKey(a => a.ZoneId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Designation>()
                .HasOne(d => d.Department)
                .WithMany(dep => dep.Designations)
                .HasForeignKey(d => d.DepartmentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Designation>()
                .Ignore(d => d.Company);

            // Configure User email uniqueness (case-insensitive, only for non-deleted users)
            modelBuilder.Entity<User>()
                .HasIndex(u => u.ContactEmail)
                .IsUnique()
                .HasDatabaseName("IX_Users_ContactEmail_Unique")
                .HasFilter("\"IsDeleted\" = false");

            // Configure UserCompany junction table
            modelBuilder.Entity<UserCompany>()
                .HasOne(uc => uc.User)
                .WithMany()
                .HasForeignKey(uc => uc.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserCompany>()
                .HasOne(uc => uc.Company)
                .WithMany()
                .HasForeignKey(uc => uc.CompanyId)
                .OnDelete(DeleteBehavior.Cascade);

            // Ensure unique combination of UserId and CompanyId
            modelBuilder.Entity<UserCompany>()
                .HasIndex(uc => new { uc.UserId, uc.CompanyId })
                .IsUnique();

            // Configure ActivityComment table
            modelBuilder.Entity<ActivityComment>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.ActivityId, e.ActivityType })
                    .HasDatabaseName("IX_ActivityComments_ActivityId_Type");
                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("IX_ActivityComments_CompanyId");
            });

            // Configure ActivityParticipant table
            modelBuilder.Entity<ActivityParticipant>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.ActivityId, e.ActivityType })
                    .HasDatabaseName("IX_ActivityParticipants_ActivityId_Type");
                entity.HasIndex(e => e.UserId)
                    .HasDatabaseName("IX_ActivityParticipants_UserId");
                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("IX_ActivityParticipants_CompanyId");
                // Navigation: user lookup (no cascade delete — preserve history)
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Configure ActivityHistory table
            modelBuilder.Entity<ActivityHistory>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                // Composite index for efficient history retrieval (ActivityId ASC, ChangedAt DESC)
                entity.HasIndex(e => new { e.ActivityId, e.ChangedAt })
                    .HasDatabaseName("IX_ActivityHistories_ActivityId_ChangedAt")
                    .IsDescending(false, true);
                
                // Foreign key to User with Restrict to preserve history even if user deleted
                entity.HasOne(e => e.ChangedByUser)
                    .WithMany()
                    .HasForeignKey(e => e.ChangedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                // Column configurations
                entity.Property(e => e.ActivityType).HasMaxLength(50).IsRequired();
                entity.Property(e => e.FieldName).HasMaxLength(100).IsRequired();
                entity.Property(e => e.OldValue).HasColumnType("text");
                entity.Property(e => e.NewValue).HasColumnType("text");
            });

            // ===== File Management Module Configurations =====

            // Configure Folders table
            modelBuilder.Entity<Folder>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                // Indexes
                entity.HasIndex(e => e.CreatedByUserId)
                    .HasDatabaseName("IX_Folders_CreatedByUserId")
                    .HasFilter("\"IsDeleted\" = false");
                
                entity.HasIndex(e => e.ParentFolderId)
                    .HasDatabaseName("IX_Folders_ParentFolderId")
                    .HasFilter("\"IsDeleted\" = false");
                
                entity.HasIndex(e => e.CompanyId)
                    .HasDatabaseName("IX_Folders_CompanyId")
                    .HasFilter("\"IsDeleted\" = false");
                
                // Foreign keys
                entity.HasOne(e => e.CreatedBy)
                    .WithMany()
                    .HasForeignKey(e => e.CreatedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.ParentFolder)
                    .WithMany(f => f.ChildFolders)
                    .HasForeignKey(e => e.ParentFolderId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.EncryptionKey)
                    .WithMany()
                    .HasForeignKey(e => e.EncryptionKeyId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                // Properties
                entity.Property(e => e.Name).HasMaxLength(255).IsRequired();
            });

            // Configure FolderMembers table
            modelBuilder.Entity<FolderMember>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                // Indexes
                entity.HasIndex(e => e.FolderId)
                    .HasDatabaseName("IX_FolderMembers_FolderId");
                
                entity.HasIndex(e => e.UserId)
                    .HasDatabaseName("IX_FolderMembers_UserId");
                
                // Foreign keys
                entity.HasOne(e => e.Folder)
                    .WithMany(f => f.Members)
                    .HasForeignKey(e => e.FolderId)
                    .OnDelete(DeleteBehavior.Cascade);
                
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.AddedBy)
                    .WithMany()
                    .HasForeignKey(e => e.AddedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Configure Files table
            modelBuilder.Entity<FileEntity>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                // Indexes
                entity.HasIndex(e => e.FolderId)
                    .HasDatabaseName("IX_Files_FolderId")
                    .HasFilter("\"IsDeleted\" = false");
                
                entity.HasIndex(e => e.UploaderUserId)
                    .HasDatabaseName("IX_Files_UploaderUserId");
                
                entity.HasIndex(e => e.UploadedAt)
                    .HasDatabaseName("IX_Files_UploadedAt")
                    .HasFilter("\"IsDeleted\" = false");
                
                // Foreign keys
                entity.HasOne(e => e.Folder)
                    .WithMany(f => f.Files)
                    .HasForeignKey(e => e.FolderId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.Uploader)
                    .WithMany()
                    .HasForeignKey(e => e.UploaderUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.EncryptionKey)
                    .WithMany()
                    .HasForeignKey(e => e.EncryptionKeyId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                // Properties
                entity.Property(e => e.OriginalFileName).HasMaxLength(500).IsRequired();
                entity.Property(e => e.StoredFileName).HasMaxLength(500).IsRequired();
                entity.Property(e => e.MimeType).HasMaxLength(200).IsRequired();
                entity.Property(e => e.ChecksumSHA256).HasMaxLength(64).IsRequired();
            });

            // Configure FilePermissions table
            modelBuilder.Entity<FilePermission>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                // Indexes
                entity.HasIndex(e => e.FileId)
                    .HasDatabaseName("IX_FilePermissions_FileId");
                
                entity.HasIndex(e => e.GrantedToUserId)
                    .HasDatabaseName("IX_FilePermissions_GrantedToUserId");
                
                // Foreign keys
                entity.HasOne(e => e.File)
                    .WithMany(f => f.Permissions)
                    .HasForeignKey(e => e.FileId)
                    .OnDelete(DeleteBehavior.Cascade);
                
                entity.HasOne(e => e.GrantedTo)
                    .WithMany()
                    .HasForeignKey(e => e.GrantedToUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.GrantedBy)
                    .WithMany()
                    .HasForeignKey(e => e.GrantedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Configure FileShares table
            modelBuilder.Entity<FileShareEntity>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                // Indexes
                entity.HasIndex(e => e.SharedToUserId)
                    .HasDatabaseName("IX_FileShares_SharedToUserId");
                
                entity.HasIndex(e => e.FileId)
                    .HasDatabaseName("IX_FileShares_FileId");
                
                // Foreign keys
                entity.HasOne(e => e.File)
                    .WithMany(f => f.Shares)
                    .HasForeignKey(e => e.FileId)
                    .OnDelete(DeleteBehavior.Cascade);
                
                entity.HasOne(e => e.SharedBy)
                    .WithMany()
                    .HasForeignKey(e => e.SharedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.SharedTo)
                    .WithMany()
                    .HasForeignKey(e => e.SharedToUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                // Properties
                entity.Property(e => e.Message).HasMaxLength(1000);
            });

            // Configure FileLogs table
            modelBuilder.Entity<FileLog>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                // Composite indexes for efficient log retrieval
                entity.HasIndex(e => new { e.FolderId, e.Timestamp })
                    .HasDatabaseName("IX_FileLogs_FolderId_Timestamp")
                    .IsDescending(false, true);
                
                entity.HasIndex(e => new { e.FileId, e.Timestamp })
                    .HasDatabaseName("IX_FileLogs_FileId_Timestamp")
                    .IsDescending(false, true);
                
                entity.HasIndex(e => new { e.ActorUserId, e.Timestamp })
                    .HasDatabaseName("IX_FileLogs_ActorUserId_Timestamp")
                    .IsDescending(false, true);
                
                // Foreign keys
                entity.HasOne(e => e.Folder)
                    .WithMany()
                    .HasForeignKey(e => e.FolderId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.File)
                    .WithMany()
                    .HasForeignKey(e => e.FileId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                entity.HasOne(e => e.Actor)
                    .WithMany()
                    .HasForeignKey(e => e.ActorUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                
                // Properties
                entity.Property(e => e.IPAddress).HasMaxLength(45).IsRequired();
                entity.Property(e => e.UserAgent).HasMaxLength(500).IsRequired();
                entity.Property(e => e.MetaJson).HasColumnType("jsonb");
            });

            // Configure FileNotifications table
            modelBuilder.Entity<FileNotification>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                // Indexes
                entity.HasIndex(e => new { e.RecipientUserId, e.IsRead })
                    .HasDatabaseName("IX_FileNotifications_RecipientUserId_IsRead");
                
                entity.HasIndex(e => e.CreatedAt)
                    .HasDatabaseName("IX_FileNotifications_CreatedAt")
                    .IsDescending();
                
                // Foreign keys
                entity.HasOne(e => e.Recipient)
                    .WithMany()
                    .HasForeignKey(e => e.RecipientUserId)
                    .OnDelete(DeleteBehavior.Cascade);
                
                entity.HasOne(e => e.RelatedFile)
                    .WithMany()
                    .HasForeignKey(e => e.RelatedFileId)
                    .OnDelete(DeleteBehavior.SetNull);
                
                entity.HasOne(e => e.RelatedFolder)
                    .WithMany()
                    .HasForeignKey(e => e.RelatedFolderId)
                    .OnDelete(DeleteBehavior.SetNull);
                
                // Properties
                entity.Property(e => e.Message).HasMaxLength(1000).IsRequired();
            });

            // Configure EncryptionKeys table
            modelBuilder.Entity<EncryptionKey>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                // Properties
                entity.Property(e => e.KeyReference).HasMaxLength(500).IsRequired();
                entity.Property(e => e.WrappedDEK).HasMaxLength(1000).IsRequired();
            });

            // Configure ExternalShare table
            modelBuilder.Entity<ExternalShareEntity>(entity =>
            {
                entity.HasKey(e => e.Id);
                
                entity.HasIndex(e => e.Token)
                    .IsUnique()
                    .HasDatabaseName("IX_ExternalShares_Token");
                
                entity.HasIndex(e => e.EntityId)
                    .HasDatabaseName("IX_ExternalShares_EntityId");

                entity.HasIndex(e => e.SharedByUserId)
                    .HasDatabaseName("IX_ExternalShares_SharedByUserId");

                entity.HasOne(e => e.SharedBy)
                    .WithMany()
                    .HasForeignKey(e => e.SharedByUserId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.Property(e => e.Token).HasMaxLength(128).IsRequired();
                entity.Property(e => e.RecipientEmail).HasMaxLength(256).IsRequired();
            });

            // Configure LeadScore table
            modelBuilder.Entity<LeadScore>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.LeadId).IsUnique();
                entity.HasIndex(e => e.Band);
                entity.HasIndex(e => new { e.CompanyId, e.Band });
                entity.HasIndex(e => e.TotalScore).IsDescending();
                
                entity.HasOne(e => e.Lead)
                    .WithMany()
                    .HasForeignKey(e => e.LeadId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configure LeadScoreHistory table
            modelBuilder.Entity<LeadScoreHistory>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.LeadId, e.CalculatedAt })
                    .HasDatabaseName("IX_LeadScoreHistories_LeadId_CalculatedAt")
                    .IsDescending(false, true);
                entity.HasIndex(e => e.CompanyId);
                
                entity.HasOne(e => e.Lead)
                    .WithMany()
                    .HasForeignKey(e => e.LeadId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configure LeadBehavioralSignal table
            modelBuilder.Entity<LeadBehavioralSignal>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.LeadId, e.OccurredAt })
                    .HasDatabaseName("IX_LeadBehavioralSignals_LeadId_OccurredAt")
                    .IsDescending(false, true);
                entity.HasIndex(e => e.SignalType);
                entity.HasIndex(e => new { e.CompanyId, e.SignalType });
                
                entity.Property(e => e.Metadata).HasColumnType("jsonb");
                
                entity.HasOne(e => e.Lead)
                    .WithMany()
                    .HasForeignKey(e => e.LeadId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configure CompanyFirmographicProfile table
            modelBuilder.Entity<CompanyFirmographicProfile>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.ClientCompanyId).IsUnique();
                entity.HasIndex(e => e.CompanyId);
                
                entity.Property(e => e.BudgetMetadata).HasColumnType("jsonb");
                
                entity.HasOne(e => e.ClientCompany)
                    .WithMany()
                    .HasForeignKey(e => e.ClientCompanyId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configure LeadScoringConfiguration table
            modelBuilder.Entity<LeadScoringConfiguration>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.ConfigKey, e.CompanyId })
                    .IsUnique()
                    .HasDatabaseName("IX_LeadScoringConfigurations_ConfigKey_CompanyId");
                entity.HasIndex(e => e.Category);
            });

            // Configure RoleDecisionPowerMapping table
            modelBuilder.Entity<RoleDecisionPowerMapping>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.Designation, e.CompanyId })
                    .HasDatabaseName("IX_RoleDecisionPowerMappings_Designation_CompanyId");
                entity.HasIndex(e => e.DecisionPowerLevel);
            });

            // Configure IndustryICPMapping table
            modelBuilder.Entity<IndustryICPMapping>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.IndustryName, e.CompanyId })
                    .HasDatabaseName("IX_IndustryICPMappings_IndustryName_CompanyId");
                entity.HasIndex(e => e.FitScore);
            });

            // Configure ManagerSdrAssignment table
            modelBuilder.Entity<ManagerSdrAssignment>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => new { e.ManagerUserId, e.SdrUserId, e.CompanyId })
                    .IsUnique()
                    .HasDatabaseName("IX_ManagerSdrAssignments_Unique");
                entity.HasOne(e => e.Manager)
                    .WithMany()
                    .HasForeignKey(e => e.ManagerUserId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(e => e.Sdr)
                    .WithMany()
                    .HasForeignKey(e => e.SdrUserId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Configure NotificationLog table
            modelBuilder.Entity<NotificationLog>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.Status);
                entity.HasIndex(e => new { e.Status, e.RetryCount });
            });
        }
    }
}
