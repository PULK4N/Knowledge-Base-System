using TaskModule.Persistence;
using TaskModule.Application.Queries;
using EventSourcing.Shared.Interfaces;
using AdministrationModule.Application.Persistence;
using AdministrationModule.Application.Persistence.ToolCalls;
using AdministrationModule.Persistence;
using AttachmentsModule.Application;
using AttachmentsModule.Persistence;
using EmbeddingModule;
using EventSourcing.Persistence;
using EventSourcing.Shared.Models;
using FeatureModule.Persistence;
using FeatureModule.Persistence.Interfaces;
using HookModule.Persistence;
using IdentityModule.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MemoryModule.Persistence;
using MemoryModule.Persistence.Interfaces;
using PolicyModule.Persistence;
using ProjectModule.Persistence;
using SkillsModule.Persistence;
using SkillsModule.Persistence.Interfaces;
using SharedModule.Persistence;
using UUIDNext;

namespace PostgreSqlModule;

public static class InjectionSetup
{
    public static IServiceCollection RegisterPostgreSqlModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var connectionString = configuration.GetConnectionString(
            PostgreSqlModuleDefaults.ConnectionStringName
        );

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{PostgreSqlModuleDefaults.ConnectionStringName}' is required."
            );
        }

        services.RegisterEventSourcingPersistence(
            CreateProviderNeutralConfiguration(configuration)
        );
        services.AddScoped<IEntityRelationRepository, EntityRelationRepository>();
        services.RegisterAdministrationModulePersistence();
        services.RegisterFeatureModulePersistence();
        services.AddScoped<
            IFeatureRecordSearchRepository,
            PostgreSqlFeatureRecordSearchRepository
        >();

        services.AddDbContext<EventSourcingDbContext>(
            options =>
                PostgreSqlDbContextOptions.Configure(
                    options,
                    connectionString,
                    PostgreSqlModuleDefaults
                        .EventSourcingMigrationsHistoryTable
                )
        );

        services.Replace(
            ServiceDescriptor.Scoped<EventSourcingDbContext>(
                serviceProvider =>
                    new PostgreSqlEventSourcingDbContext(
                        serviceProvider.GetRequiredService<
                            DbContextOptions<EventSourcingDbContext>
                        >()
                    )
            )
        );

        services.AddScoped(
            serviceProvider =>
                (PostgreSqlEventSourcingDbContext)serviceProvider
                    .GetRequiredService<EventSourcingDbContext>()
        );
        // Login cookies are signed with these keys. Keeping them in PostgreSQL lets cookies survive
        // an API restart or rebuild; the fixed application name keeps them valid across deployments.
        services
            .AddDataProtection()
            .PersistKeysToDbContext<PostgreSqlEventSourcingDbContext>()
            .SetApplicationName(PostgreSqlModuleDefaults.DataProtectionApplicationName);

        services.AddDbContext<AttachmentsModuleDbContext>(
            options =>
                PostgreSqlDbContextOptions.Configure(
                    options,
                    connectionString,
                    PostgreSqlModuleDefaults.AttachmentsMigrationsHistoryTable
                )
        );
        services.AddScoped<
            IAttachmentContentStorage,
            AttachmentContentStorage
        >();
        services.RegisterSkillsModulePersistence();
        services.AddScoped<ISequenceList, PostgreSqlSequenceRepository>();
        services.AddScoped<ISequenceWriter, PostgreSqlSequenceRepository>();
        services.AddScoped<IProjector, SequenceListProjector>();
        services.AddScoped<
            ISkillSearchRepository,
            PostgreSqlSkillSearchRepository
        >();
        services.AddScoped<ISkillsModuleDbContext>(
            serviceProvider =>
                (ISkillsModuleDbContext)serviceProvider
                    .GetRequiredService<EventSourcingDbContext>()
        );

        services.RegisterPolicyModulePersistence();
        services.AddScoped<IPolicyModuleDbContext>(
            serviceProvider =>
                (IPolicyModuleDbContext)serviceProvider
                    .GetRequiredService<EventSourcingDbContext>()
        );
        services.RegisterProjectModulePersistence();
        services.AddScoped<IProjectModuleDbContext>(
            serviceProvider =>
                (IProjectModuleDbContext)serviceProvider
                    .GetRequiredService<EventSourcingDbContext>()
        );
        services.RegisterHookModulePersistence();
        services.AddScoped<IHookModuleDbContext>(
            serviceProvider =>
                (IHookModuleDbContext)serviceProvider
                    .GetRequiredService<EventSourcingDbContext>()
        );
        services.RegisterIdentityModulePersistence();
        services.AddScoped<IIdentityModuleDbContext>(
            serviceProvider =>
                (IIdentityModuleDbContext)serviceProvider
                    .GetRequiredService<EventSourcingDbContext>()
        );
        services.AddScoped<IFeatureModuleDbContext>(
            serviceProvider =>
                (IFeatureModuleDbContext)serviceProvider
                    .GetRequiredService<EventSourcingDbContext>()
        );
        services.AddScoped<IEntityRelationDbContext>(
            serviceProvider =>
                (IEntityRelationDbContext)serviceProvider
                    .GetRequiredService<EventSourcingDbContext>()
        );
        services.AddScoped<
            IMemorySearchRepository,
            PostgreSqlMemorySearchRepository
        >();
        services.AddScoped<
            IMemorySummaryRepository,
            PostgreSqlMemorySummaryRepository
        >();
        services.AddScoped<
            IMemoryConversationRepository,
            PostgreSqlMemoryConversationRepository
        >();
        services.AddScoped<
            IMemoryToolCallRepository,
            PostgreSqlMemoryToolCallRepository
        >();
        services.RegisterTextEmbeddings(configuration);
        services.AddScoped<
            IProjectionEmbeddingCache,
            PostgreSqlProjectionEmbeddingCache
        >();
        services.AddScoped<
            IPendingEmbeddingRepository,
            PostgreSqlPendingEmbeddingRepository
        >();
        services.AddScoped<
            IProjectionEmbeddingGenerator,
            StoredProjectionEmbeddingGenerator
        >();
        services.AddScoped<CachedProjectionEmbeddingGenerator>();
        services.AddScoped<
            IEmbeddingCacheAdministrationRepository,
            EmbeddingCacheAdministrationRepository
        >();
        services.AddScoped<
            IToolCallCleanupRepository,
            PostgreSqlToolCallCleanupRepository
        >();
        services.AddScoped<
            IKnowledgeSearchRepository,
            PostgreSqlKnowledgeSearchRepository
        >();
        services.AddScoped<
            IMemorySearchProjectionWriter,
            PostgreSqlMemorySearchProjectionWriter
        >();
        services.AddScoped<
            ISkillSearchProjectionWriter,
            PostgreSqlSkillSearchProjectionWriter
        >();
        services.AddScoped<
            IFeatureSearchProjectionWriter,
            PostgreSqlFeatureSearchProjectionWriter
        >();
        services.RegisterMemoryModulePersistence();
        DatabaseFriendlyGuidGenerator.SetDefaultGuidGenerationDatabase(
            Database.PostgreSql
        );

        return services;
    }

    private static IConfiguration CreateProviderNeutralConfiguration(
        IConfiguration configuration
    ) =>
        new ConfigurationBuilder()
            .AddConfiguration(configuration)
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["UseSqlServer"] = bool.FalseString
                }
            )
            .Build();
}
