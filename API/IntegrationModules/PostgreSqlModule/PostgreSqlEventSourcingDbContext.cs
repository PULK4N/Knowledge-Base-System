using TaskModule.Persistence;
using EventSourcing.Persistence;
using EventSourcing.Persistence.Models;
using FeatureModule.Persistence;
using FeatureModule.Persistence.Models;
using HookModule.Persistence;
using HookModule.Persistence.Models;
using IdentityModule.Persistence;
using IdentityModule.Persistence.Models;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PolicyModule.Persistence;
using PolicyModule.Persistence.Models;
using ProjectModule.Persistence;
using ProjectModule.Persistence.Models;
using SkillsModule.Persistence;
using SkillsModule.Persistence.Models;
using SharedModule.Persistence;

namespace PostgreSqlModule;

internal sealed class PostgreSqlEventSourcingDbContext(
    DbContextOptions<EventSourcingDbContext> options
) : EventSourcingDbContext(options),
    IEntityRelationDbContext,
    IFeatureModuleDbContext,
    IHookModuleDbContext,
    IIdentityModuleDbContext,
    IPolicyModuleDbContext,
    IProjectModuleDbContext,
    ISkillsModuleDbContext,
    IDataProtectionKeyContext
{
    public DbSet<EntityRelation> EntityRelations => Set<EntityRelation>();
    public DbSet<FeatureSummaryEntry> FeatureSummaries =>
        Set<FeatureSummaryEntry>();
    public DbSet<FeatureSearchEntry> FeatureSearchEntries =>
        Set<FeatureSearchEntry>();
    public DbSet<GeneralPolicyText> GeneralPolicyTexts =>
        Set<GeneralPolicyText>();
    public DbSet<ProjectPolicyText> ProjectPolicyTexts =>
        Set<ProjectPolicyText>();
    public DbSet<PolicyProjectSummaryEntry> PolicyProjectSummaries =>
        Set<PolicyProjectSummaryEntry>();
    public DbSet<TopicPolicyText> TopicPolicyTexts =>
        Set<TopicPolicyText>();
    public DbSet<ProjectPolicyTopic> ProjectPolicyTopics =>
        Set<ProjectPolicyTopic>();
    public DbSet<AgentFamilyPolicyText> AgentFamilyPolicyTexts =>
        Set<AgentFamilyPolicyText>();
    public DbSet<SkillSummaryEntry> SkillSummaries =>
        Set<SkillSummaryEntry>();
    public DbSet<SkillListEntry> SkillListEntries =>
        Set<SkillListEntry>();
    public DbSet<SkillListTagEntry> SkillListTags =>
        Set<SkillListTagEntry>();
    public DbSet<LuaHookListEntry> LuaHookListEntries =>
        Set<LuaHookListEntry>();
    public DbSet<AccountListEntry> AccountListEntries =>
        Set<AccountListEntry>();
    public DbSet<DataProtectionKey> DataProtectionKeys =>
        Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<SequenceEntry>(entry =>
        {
            entry.ToTable("TaskSequences");
            entry.HasKey(sequence => sequence.Id);
            entry.Property(sequence => sequence.Id).ValueGeneratedNever();
            entry.HasIndex(sequence => new { sequence.IsCompleted, sequence.UpdatedAt });
            entry.HasIndex(sequence => new { sequence.ProjectId, sequence.IsCompleted, sequence.UpdatedAt });
        });
        modelBuilder.HasPostgresExtension("vector");
        modelBuilder.HasPostgresExtension("pg_trgm");

        modelBuilder.Entity<EmbeddingCacheEntry>(
            entry =>
            {
                entry.ToTable("EmbeddingCacheEntries");
                entry.HasKey(cacheEntry => cacheEntry.TextHash);
                entry.Property(cacheEntry => cacheEntry.TextHash)
                    .HasMaxLength(64);
                entry.Property(cacheEntry => cacheEntry.Embedding)
                    .HasColumnType("vector(1024)")
                    .IsRequired();
            }
        );

        modelBuilder.Entity<PendingEmbeddingEntry>(
            entry =>
            {
                entry.ToTable("PendingEmbeddings");
                entry.HasKey(
                    pending => new
                    {
                        pending.ProjectorName,
                        pending.AggregateId,
                        pending.TextHash
                    }
                );
                entry.Property(pending => pending.ProjectorName).HasMaxLength(200);
                entry.Property(pending => pending.TextHash).HasMaxLength(64);
                entry.Property(pending => pending.StateMachineId).HasMaxLength(200);
            }
        );

        modelBuilder.Entity<EntityRelation>(
            relation =>
            {
                relation.ToTable("EntityRelations");
                relation.HasKey(entry => entry.Id);
                relation.HasIndex(
                    entry => new
                    {
                        entry.EntityId,
                        entry.RelatedEntityId
                    }
                ).IsUnique();
                relation
                    .Property(entry => entry.RelationType)
                    .HasMaxLength(20)
                    .IsRequired();
                relation
                    .Property(entry => entry.RelatedEntitySummary)
                    .IsRequired();
            }
        );

        var payloadMessage = modelBuilder.Entity<SerializedPayloadMessage>();

        payloadMessage.Ignore(message => message.Version);
        payloadMessage
            .Property<uint>("xmin")
            .HasColumnName("xmin")
            .IsRowVersion();

        modelBuilder.Entity<ProjectPolicyText>(
            policyText =>
            {
                policyText.HasKey(text => text.Id);
                policyText
                    .HasIndex(text => text.ProjectAggregateId)
                    .IsUnique();
                policyText.Property(text => text.Text).IsRequired();
            }
        );

        modelBuilder.Entity<PolicyProjectSummaryEntry>(
            summary =>
            {
                summary.HasKey(project => project.Id);
                summary
                    .HasIndex(project => project.ProjectAggregateId)
                    .IsUnique();
                summary
                    .HasIndex(project => project.ProjectName)
                    .IsUnique();
                summary.Property(project => project.ProjectName).IsRequired();
                summary.HasIndex(project => new
                {
                    project.UpdatedAt,
                    project.ProjectName,
                    project.ProjectAggregateId
                }).IsDescending(true, false, false);
                summary
                    .Property(project => project.RepositoryPathsJson)
                    .IsRequired();
            }
        );

        modelBuilder.Entity<GeneralPolicyText>(
            policyText =>
            {
                policyText.HasKey(text => text.Id);
                policyText
                    .HasIndex(text => text.AggregateId)
                    .IsUnique();
                policyText.Property(text => text.Text).IsRequired();
            }
        );

        modelBuilder.Entity<TopicPolicyText>(
            policyText =>
            {
                policyText.HasKey(text => text.Id);
                policyText
                    .HasIndex(text => text.TopicName)
                    .IsUnique();
                policyText.Property(text => text.Text).IsRequired();
            }
        );

        modelBuilder.Entity<AgentFamilyPolicyText>(
            policyText =>
            {
                policyText.HasKey(text => text.Id);
                policyText
                    .HasIndex(text => text.AgentFamilyName)
                    .IsUnique();
                policyText.Property(text => text.Text).IsRequired();
            }
        );

        modelBuilder.Entity<ProjectPolicyTopic>(
            relation =>
            {
                relation.HasKey(topic => topic.Id);
                relation.HasIndex(
                    topic =>
                        new
                        {
                            topic.ProjectAggregateId,
                            topic.TopicName
                        }
                ).IsUnique();
            }
        );

        modelBuilder.Entity<SkillSummaryEntry>(
            skill =>
            {
                skill.HasKey(summary => summary.Id);
                skill
                    .HasIndex(summary => summary.SkillAggregateId)
                    .IsUnique();
                skill.HasIndex(summary => summary.Name).IsUnique();
                skill.Property(summary => summary.Name).IsRequired();
            }
        );

        modelBuilder.Entity<DataProtectionKey>(
            key => key.ToTable("DataProtectionKeys")
        );

        modelBuilder.Entity<LuaHookListEntry>(
            hook =>
            {
                hook.ToTable("LuaHooks");
                hook.HasKey(entry => entry.HookId);
                hook.Property(entry => entry.HookId).ValueGeneratedNever();
                hook.Property(entry => entry.Name).IsRequired();
                hook.Property(entry => entry.EventName).IsRequired();
            }
        );

        modelBuilder.Entity<AccountListEntry>(
            account =>
            {
                account.ToTable("AccountList");
                account.HasKey(entry => entry.AccountId);
                account.Property(entry => entry.UserName).IsRequired();
                account.Property(entry => entry.DisplayName).IsRequired();
                account.Property(entry => entry.Permissions).IsRequired();
                account.Property(entry => entry.Model).IsRequired();
                account.Property(entry => entry.Reasoning).IsRequired();
            }
        );

        modelBuilder.Entity<SkillListEntry>(
            skill =>
            {
                skill.ToTable("SkillListEntries");
                skill.HasKey(entry => entry.Id);
                skill
                    .HasIndex(entry => entry.SkillAggregateId)
                    .IsUnique();
                skill.HasIndex(
                    entry => new
                    {
                        entry.NormalizedName,
                        entry.Name,
                        entry.SkillAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                skill.HasIndex(
                    entry => new
                    {
                        entry.ReferenceCount,
                        entry.SkillAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                skill.HasIndex(
                    entry => new
                    {
                        entry.AttachmentCount,
                        entry.SkillAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                skill.HasIndex(
                    entry => new
                    {
                        entry.UpdatedAt,
                        entry.SkillAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                skill
                    .HasIndex(entry => entry.SearchText)
                    .HasMethod("GIN")
                    .HasOperators("gin_trgm_ops")
                    .HasFilter("\"IsDeleted\" = FALSE");
                skill.Property(entry => entry.Name).IsRequired();
                skill.Property(entry => entry.NormalizedName).IsRequired();
                skill.Property(entry => entry.Description).IsRequired();
                skill.Property(entry => entry.SearchText).IsRequired();
                skill
                    .HasMany(entry => entry.Tags)
                    .WithOne()
                    .HasForeignKey(tag => tag.SkillListEntryId)
                    .OnDelete(DeleteBehavior.Cascade);
            }
        );

        modelBuilder.Entity<SkillListTagEntry>(
            tag =>
            {
                tag.ToTable("SkillListTags");
                tag.HasKey(entry => entry.Id);
                tag.HasIndex(
                    entry => new
                    {
                        entry.SkillListEntryId,
                        entry.NormalizedTag
                    }
                ).IsUnique();
                tag.HasIndex(
                    entry => new
                    {
                        entry.NormalizedTag,
                        entry.SkillListEntryId
                    }
                );
                tag.Property(entry => entry.Tag).IsRequired();
                tag.Property(entry => entry.NormalizedTag).IsRequired();
            }
        );

        modelBuilder.Entity<FeatureSummaryEntry>(
            feature =>
            {
                feature.HasKey(summary => summary.Id);
                feature
                    .HasIndex(summary => summary.FeatureAggregateId)
                    .IsUnique();
                feature.HasIndex(summary => summary.ProjectId);
                feature.HasIndex(summary => summary.Name).IsUnique();
                feature.Property(summary => summary.Name).IsRequired();
                feature.Property(summary => summary.Summary).IsRequired();
                feature.Property(summary => summary.Status).IsRequired();
            }
        );

        modelBuilder.Entity<FeatureSearchEntry>(
            feature =>
            {
                feature.ToTable("FeatureSearchEntries");
                feature.HasKey(entry => entry.Id);
                feature
                    .HasIndex(entry => entry.FeatureAggregateId)
                    .IsUnique();
                feature.HasIndex(
                    entry => new
                    {
                        entry.NormalizedName,
                        entry.Name,
                        entry.FeatureAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                feature.HasIndex(
                    entry => new
                    {
                        entry.ProjectId,
                        entry.NormalizedName,
                        entry.Name,
                        entry.FeatureAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                feature.HasIndex(
                    entry => new
                    {
                        entry.ProjectId,
                        entry.UpdatedAt,
                        entry.FeatureAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                feature.HasIndex(
                    entry => new
                    {
                        entry.UpdatedAt,
                        entry.FeatureAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                feature.HasIndex(
                    entry => new
                    {
                        entry.ProjectId,
                        entry.PlanCount,
                        entry.FeatureAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                feature.HasIndex(
                    entry => new
                    {
                        entry.ProjectId,
                        entry.RecordCount,
                        entry.FeatureAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                feature.HasIndex(
                    entry => new
                    {
                        entry.PlanCount,
                        entry.FeatureAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                feature.HasIndex(
                    entry => new
                    {
                        entry.RecordCount,
                        entry.FeatureAggregateId
                    }
                ).HasFilter("\"IsDeleted\" = FALSE");
                feature
                    .HasIndex(entry => entry.SearchText)
                    .HasMethod("GIN")
                    .HasOperators("gin_trgm_ops")
                    .HasFilter("\"IsDeleted\" = FALSE");
                feature.Property(entry => entry.Name).IsRequired();
                feature.Property(entry => entry.NormalizedName).IsRequired();
                feature.Property(entry => entry.Summary).IsRequired();
                feature.Property(entry => entry.SearchText).IsRequired();
                feature.Property(entry => entry.Status).IsRequired();
            }
        );

        modelBuilder.Entity<MemorySearchEntry>(
            memory =>
            {
                memory.ToTable("MemorySearchEntries");
                memory.HasKey(
                    entry =>
                        new
                        {
                            entry.MemoryAggregateId,
                            entry.PromptId,
                            entry.HookIndex,
                            entry.ChunkIndex
                        }
                );
                memory.Property(entry => entry.HookEventName).IsRequired();
                memory.Property(entry => entry.Text).IsRequired();
                memory
                    .Property(entry => entry.Embedding)
                    .HasColumnType("vector(1024)");
                memory
                    .HasGeneratedTsVectorColumn(
                        entry => entry.SearchVector,
                        "simple",
                        entry => new
                        {
                            entry.HookEventName,
                            entry.Text
                        }
                    )
                    .HasIndex(entry => entry.SearchVector)
                    .HasMethod("GIN");
                memory
                    .HasIndex(entry => entry.Embedding)
                    .HasMethod("hnsw")
                    .HasOperators("vector_cosine_ops");
                memory.HasIndex(entry => entry.ThreadId);
                memory.HasIndex(entry => entry.PromptStartTimestamp);
                memory.HasIndex(entry => entry.Model);
            }
        );

        modelBuilder.Entity<MemorySummaryEntry>(
            memory =>
            {
                memory.ToTable("MemorySummaryEntries");
                memory.HasKey(summary => summary.MemoryAggregateId);
                memory
                    .Property(summary => summary.MemoryAggregateId)
                    .ValueGeneratedNever();
                memory.Property(summary => summary.SessionTitle).IsRequired();
                memory.Property(summary => summary.Summary).IsRequired();
                memory
                    .Property(summary => summary.Models)
                    .IsRequired()
                    .HasDefaultValueSql("ARRAY[]::text[]");
                memory.HasIndex(summary => summary.ThreadId);
                memory.HasIndex(summary => summary.LastActivityTimestamp);
                memory.HasIndex(summary => summary.Models).HasMethod("GIN");
            }
        );

        modelBuilder.Entity<MemoryConversationEntry>(
            memory =>
            {
                memory.ToTable("MemoryConversationEntries");
                memory.HasKey(
                    message =>
                        new
                        {
                            message.MemoryAggregateId,
                            message.PromptId,
                            message.HookIndex
                        }
                );
                memory.Property(message => message.HookEventName).IsRequired();
                memory.Property(message => message.Role).IsRequired();
                memory.Property(message => message.Message).IsRequired();
                memory.Property(message => message.PayloadJson).IsRequired();
                memory.HasIndex(message => message.ThreadId);
                memory.HasIndex(
                    message =>
                        new { message.MemoryAggregateId, message.Timestamp }
                );
            }
        );

        modelBuilder.Entity<MemoryConversationCommentaryEntry>(
            commentary =>
            {
                commentary.ToTable("MemoryConversationCommentaries");
                commentary.HasKey(
                    entry =>
                        new
                        {
                            entry.MemoryAggregateId,
                            entry.PromptId,
                            entry.ItemId
                        }
                );
                commentary.Property(entry => entry.Text).IsRequired();
                commentary.HasIndex(
                    entry =>
                        new { entry.MemoryAggregateId, entry.Timestamp }
                );
            }
        );

        modelBuilder.Entity<MemoryToolCallEntry>(
            memory =>
            {
                memory.ToTable("MemoryToolCallEntries");
                memory.HasKey(
                    toolCall =>
                        new
                        {
                            toolCall.MemoryAggregateId,
                            toolCall.PromptId,
                            toolCall.ToolCallIndex
                        }
                );
                memory.Property(toolCall => toolCall.ToolName).IsRequired();
                memory.Property(toolCall => toolCall.ToolUseId).IsRequired();
                memory.Property(toolCall => toolCall.Description).IsRequired();
                memory.Property(toolCall => toolCall.PayloadJson).IsRequired();
                memory.HasIndex(toolCall => toolCall.ThreadId);
                memory.HasIndex(toolCall => toolCall.ToolName);
                memory.HasIndex(
                    toolCall => toolCall.ToolName,
                    "IX_MemoryToolCallEntries_ToolName_Trigram"
                )
                    .HasMethod("GIN")
                    .HasOperators("gin_trgm_ops");
                memory
                    .HasIndex(toolCall => toolCall.Description)
                    .HasMethod("GIN")
                    .HasOperators("gin_trgm_ops");
                memory
                    .HasIndex(toolCall => toolCall.PayloadJson)
                    .HasMethod("GIN")
                    .HasOperators("gin_trgm_ops");
                memory.Property(toolCall => toolCall.InputText).IsRequired();
                memory.Property(toolCall => toolCall.OutputText).IsRequired();
                memory
                    .HasGeneratedTsVectorColumn(
                        toolCall => toolCall.InputSearchVector,
                        "simple",
                        toolCall => new { toolCall.InputText }
                    )
                    .HasIndex(toolCall => toolCall.InputSearchVector)
                    .HasMethod("GIN");
                memory
                    .HasGeneratedTsVectorColumn(
                        toolCall => toolCall.OutputSearchVector,
                        "simple",
                        toolCall => new { toolCall.OutputText }
                    )
                    .HasIndex(toolCall => toolCall.OutputSearchVector)
                    .HasMethod("GIN");
                memory.HasIndex(
                    toolCall =>
                        new { toolCall.MemoryAggregateId, toolCall.Timestamp }
                );
                memory.HasIndex(
                    toolCall => new { toolCall.PromptId, toolCall.ToolCallIndex }
                );
            }
        );

        modelBuilder.Entity<SkillSearchEntry>(
            skill =>
            {
                skill.ToTable("SkillSearchEntries");
                skill.HasKey(
                    entry =>
                        new
                        {
                            entry.SkillAggregateId,
                            entry.SourcePath,
                            entry.ChunkIndex
                        }
                );
                skill.Property(entry => entry.SkillName).IsRequired();
                skill.Property(entry => entry.SourcePath).IsRequired();
                skill.Property(entry => entry.Text).IsRequired();
                skill
                    .Property(entry => entry.Embedding)
                    .HasColumnType("vector(1024)");
                skill
                    .HasGeneratedTsVectorColumn(
                        entry => entry.SearchVector,
                        "simple",
                        entry => new
                        {
                            entry.SkillName,
                            entry.SourcePath,
                            entry.Text
                        }
                    )
                    .HasIndex(entry => entry.SearchVector)
                    .HasMethod("GIN");
                skill
                    .HasIndex(entry => entry.Embedding)
                    .HasMethod("hnsw")
                    .HasOperators("vector_cosine_ops");
                skill.HasIndex(entry => entry.SkillName);
            }
        );

        modelBuilder.Entity<FeatureRecordSearchEntry>(
            record =>
            {
                record.ToTable("FeatureRecordSearchEntries");
                record.HasKey(
                    entry =>
                        new
                        {
                            entry.FeatureAggregateId,
                            entry.RecordId,
                            entry.ChunkIndex
                        }
                );
                record.Property(entry => entry.FeatureName).IsRequired();
                record.Property(entry => entry.RecordType).IsRequired();
                record.Property(entry => entry.Title).IsRequired();
                record.Property(entry => entry.SourceType).IsRequired();
                record.Property(entry => entry.SourceReference).IsRequired();
                record.Property(entry => entry.Text).IsRequired();
                record
                    .Property(entry => entry.Embedding)
                    .HasColumnType("vector(1024)");
                record
                    .HasGeneratedTsVectorColumn(
                        entry => entry.SearchVector,
                        "simple",
                        entry => new
                        {
                            entry.FeatureName,
                            entry.RecordType,
                            entry.Title,
                            entry.SourceType,
                            entry.SourceReference,
                            entry.Text
                        }
                    )
                    .HasIndex(entry => entry.SearchVector)
                    .HasMethod("GIN");
                record
                    .HasIndex(entry => entry.Embedding)
                    .HasMethod("hnsw")
                    .HasOperators("vector_cosine_ops");
            }
        );

        modelBuilder.Entity<KnowledgeSearchEntry>(
            knowledge =>
            {
                knowledge.ToTable("KnowledgeSearchEntries");
                knowledge.HasKey(entry => entry.Id);
                knowledge.Property(entry => entry.OwnerType).IsRequired();
                knowledge.Property(entry => entry.SourceType).IsRequired();
                knowledge.Property(entry => entry.SourceKey).IsRequired();
                knowledge
                    .Property(entry => entry.MetadataJson)
                    .HasColumnName("Metadata")
                    .HasColumnType("jsonb")
                    .IsRequired();
                knowledge.Property(entry => entry.SearchableMetadata).IsRequired();
                knowledge.Property(entry => entry.Text).IsRequired();
                knowledge
                    .Property(entry => entry.Embedding)
                    .HasColumnType("vector(1024)");
                knowledge
                    .HasIndex(
                        entry => new
                        {
                            entry.OwnerType,
                            entry.OwnerAggregateId,
                            entry.SourceType,
                            entry.SourceKey,
                            entry.ChunkIndex
                        }
                    )
                    .IsUnique();
                knowledge
                    .HasGeneratedTsVectorColumn(
                        entry => entry.SearchVector,
                        "simple",
                        entry => new
                        {
                            entry.SourceType,
                            entry.SourceKey,
                            entry.SearchableMetadata,
                            entry.Text
                        }
                    )
                    .HasIndex(entry => entry.SearchVector)
                    .HasMethod("GIN");
                knowledge
                    .HasIndex(entry => entry.Embedding)
                    .HasMethod("hnsw")
                    .HasOperators("vector_cosine_ops");
            }
        );
    }
}
