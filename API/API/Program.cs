using ProjectModule.Application.Sandboxes;
using ActionModule.API;
using ActionModule.Shared;
using AdministrationModule.API.Controllers;
using AdministrationModule.Application.Commands;
using AdministrationModule.Application.Services;
using AttachmentsModule.API.Controllers;
using AttachmentsModule.Application.Queries;
using Api.Settings;
using SettingsModule.Domain;
using SettingsModule.Application;
using SettingsModule.Application.Commands;
using SettingsModule.API.Controllers;
using EmbeddingModule;
using EventSourcing.Core;
using EventSourcing.Core.Providers;
using EventSourcing.Optimizations;
using Microsoft.EntityFrameworkCore;
using OutboxProcessingModule;
using OutboxProcessingModule.Application;
using FeatureModule.API.Controllers;
using FeatureModule.Application.Commands;
using FeatureModule.Domain;
using FeatureModule.MCP;
using Microsoft.AspNetCore.Authorization;
using HookModule.API.Controllers;
using HookModule.Application;
using HookModule.Application.Commands;
using HookModule.Domain;
using HookModule.MCP;
using Microsoft.AspNetCore.Identity;
using IdentityModule.API.Authentication;
using IdentityModule.API.Controllers;
using IdentityModule.API.Executors;
using IdentityModule.Application.Executors;
using IdentityModule.Application.SessionKeys;
using IdentityModule.Application.Commands;
using IdentityModule.Domain;
using MemoryModule.API;
using MemoryModule.API.Controllers;
using MemoryModule.API.Hubs;
using MemoryModule.Application.Commands;
using MemoryModule.Domain;
using MemoryModule.MCP;
using KnowledgeSearchModule.API;
using KnowledgeSearchModule.Application;
using KnowledgeSearchModule.MCP;
using PolicyModule.API.Controllers;
using PolicyModule.Application.Commands;
using PolicyModule.Domain;
using PolicyModule.MCP;
using PostgreSqlModule;
using ProjectModule.API.Controllers;
using ProjectModule.Application;
using ProjectModule.Application.Commands;
using ProjectModule.Domain;
using ProjectModule.MCP;
using ScheduleModule.API.Controllers;
using ScheduleModule.Application;
using ScheduleModule.Application.Commands;
using ScheduleModule.Domain;
using ScheduleModule.MCP;
using TaskModule.API.Controllers;
using TaskModule.Application;
using TaskModule.Application.Commands;
using TaskModule.Domain;
using TaskModule.MCP;
using SandboxModule.API.Controllers;
using SandboxModule.Application;
using SandboxModule.Application.Commands;
using SandboxModule.MCP;
using SharedModule.DistributedMessaging.Consuming;
using SharedModule.DistributedMessaging.Projections;
using SharedModule.DistributedMessaging.Queues;
using SharedModule.Mcp;
using SkillsModule.API.Controllers;
using SkillsModule.Application.Commands;
using SkillsModule.Domain;
using SkillsModule.MCP;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseDefaultServiceProvider(
    options =>
    {
        options.ValidateScopes = true;
        options.ValidateOnBuild = true;
    }
);

builder.Configuration[YamlStateMachineDefinitionProvider.ConfigurationPath] =
    Path.Combine(AppContext.BaseDirectory, "StateMachines");

builder.Services.AddHttpContextAccessor();
var authentication = builder.Configuration.GetSection(IdentityAuthenticationSettings.SectionName);
builder.Services.Configure<IdentityAuthenticationSettings>(authentication);
var authenticationEnabled = authentication.Get<IdentityAuthenticationSettings>()?.Enabled ?? true;
builder.Services.AddIdentityAuthentication();
builder.Services.AddAuthorization(options =>
{
    // Every endpoint requires a logged-in user (cookie or session key) unless it is marked [AllowAnonymous].
    // Without the fallback policy, with authentication disabled, every endpoint is open.
    if (authenticationEnabled)
        options.FallbackPolicy = new AuthorizationPolicyBuilder(IdentityAuthentication.Scheme)
            .RequireAuthenticatedUser()
            .Build();
});
builder.Services.AddSingleton<ActionJsonTypeInfoResolver>();
builder.Services
    .AddOptions<Microsoft.AspNetCore.Mvc.JsonOptions>()
    .Configure<ActionJsonTypeInfoResolver>(
        (options, resolver) =>
            options.JsonSerializerOptions.TypeInfoResolver = resolver
    );

builder.Services
    .AddControllers(options => options.Filters.Add<UnauthorizedActionFilter>())
    .AddApplicationPart(typeof(CodeReviewSettingsController).Assembly)
    .AddApplicationPart(typeof(AdministrationController).Assembly)
    .AddApplicationPart(typeof(AttachmentsController).Assembly)
    .AddApplicationPart(typeof(FeaturesController).Assembly)
    .AddApplicationPart(typeof(AuthController).Assembly)
    .AddApplicationPart(typeof(SkillsController).Assembly)
    .AddApplicationPart(typeof(MemoryController).Assembly)
    .AddApplicationPart(typeof(KnowledgeSearchController).Assembly)
    .AddApplicationPart(typeof(GeneralPoliciesController).Assembly)
    .AddApplicationPart(typeof(ProjectPoliciesController).Assembly)
    .AddApplicationPart(typeof(SandboxRunnerController).Assembly)
    .AddApplicationPart(typeof(SchedulesController).Assembly)
    .AddApplicationPart(typeof(LuaHooksController).Assembly)
    .AddApplicationPart(typeof(TasksController).Assembly);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.RegisterPostgreSqlModule(builder.Configuration);
builder.Services.AddDbContext<SettingsDbContext>(
    options =>
        options.UseNpgsql(
            builder.Configuration.GetConnectionString(
                PostgreSqlModuleDefaults.ConnectionStringName
            ),
            npgsql =>
            {
                npgsql.MigrationsAssembly(
                    typeof(SettingsDbContext).Assembly.GetName().Name
                );
                npgsql.MigrationsHistoryTable(
                    SettingsDbContext.MigrationsHistoryTable
                );
            }
        )
);
builder.Services.AddScoped<SettingsRepository>();
builder.Services.RegisterEventSourcingOptmizations(builder.Configuration);
builder.Services.RegisterEventSourcingCore(
    typeof(SkillStateData).Assembly,
    typeof(FeatureStateData).Assembly,
    typeof(MemoryStateData).Assembly,
    typeof(GeneralPoliciesStateData).Assembly,
    typeof(ProjectStateData).Assembly,
    typeof(SettingsStateData).Assembly,
    typeof(AccountStateData).Assembly,
    typeof(ScheduleStateData).Assembly,
    typeof(LuaHookStateData).Assembly,
    typeof(TaskStateData).Assembly,
    typeof(ProjectionRefreshRequested).Assembly
);
builder.Services.RegisterActions(
    typeof(QueueProjectionReplayCommand).Assembly,
    typeof(GetAttachmentContentQuery).Assembly,
    typeof(AddFeatureCommand).Assembly,
    typeof(AddSkillCommand).Assembly,
    typeof(RecordCodexPromptHookCommand).Assembly,
    typeof(SearchKnowledgeQuery).Assembly,
    typeof(AddGeneralPolicyCommand).Assembly,
    typeof(CreateProjectCommand).Assembly,
    typeof(UpdateCodeReviewSettingsCommand).Assembly,
    typeof(CreateAgentCommand).Assembly,
    typeof(RequestHostActionCommand).Assembly,
    typeof(SaveScheduleCommand).Assembly,
    typeof(CreateLuaHookCommand).Assembly,
    typeof(SpawnAgentsCommand).Assembly
);
builder.Services.RegisterSettingsModuleApplication();
builder.Services.RegisterProjectModuleApplication();
builder.Services.AddSingleton(new SandboxServerOptions(
    builder.Configuration[SandboxServerOptions.ServerUrlKey] ?? SandboxServerOptions.DefaultServerUrl));
builder.Services.AddHttpClient<ISandboxServer, HttpSandboxServer>(client => client.Timeout = TimeSpan.FromSeconds(60));
builder.Services.RegisterSandboxModuleApplication();
builder.Services.RegisterTaskModuleApplication();
builder.Services.RegisterScheduleModuleApplication();
builder.Services.RegisterHookModuleApplication(builder.Configuration);
builder.Services.RegisterMemoryModuleApi();
builder.Services.AddSingleton<
    IPasswordHasher<AccountStateData>,
    PasswordHasher<AccountStateData>
>();
builder.Services.AddScoped<UniqueConstraintRebuildService>();
builder.Services.AddSingleton<TemporaryExecutorProvider>();
builder.Services.AddScoped<AccountExecutorReader>();
builder.Services.AddSingleton<SessionKeyProtector>();
builder.Services.AddScoped<IExecutorProvider, AccountExecutorProvider>();

builder.Services.RegisterOutboxProcessing(builder.Configuration);
builder.Services.RegisterEmbeddingWorker(builder.Configuration);

// The queue set is fixed by the YAML definitions, so it is known before the
// container exists and each queue can get its own worker.
var provisionedQueues = new ProvisionedQueueProvider(
    new YamlStateMachineDefinitionProvider(builder.Configuration)
).GetAll();

builder.Services.AddStateMachineConsumers(provisionedQueues);
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithTools(
        PolicyMcpFunctions.Create()
            .Concat(ProjectMcpFunctions.Create())
            .Concat(FeatureMcpFunctions.Create())
            .Concat(SkillMcpFunctions.Create())
            .Concat(MemoryMcpFunctions.Create())
            .Concat(KnowledgeSearchMcpFunctions.Create())
            .Concat(SandboxMcpFunctions.Create())
            .Concat(AgentTaskMcpFunctions.Create())
            .Concat(ScheduleMcpFunctions.Create())
            .Concat(LuaHookMcpFunctions.Create())
            .Select(
                function =>
                    ModelContextProtocol.Server.McpServerTool.Create(
                        function
                    )
            )
    )
    .WithEmptyToolList()
    .WithToolErrorHandling();

var app = builder.Build();

if (!authenticationEnabled)
    app.Logger.LogWarning(
        "Authentication is disabled: every endpoint is open and requests without a login run as the administrator.");

await app.Services.ApplyPostgreSqlMigrations();
await app.Services.ApplySettingsMigration();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapMcp("/mcp");
app.MapHub<MemoryHub>(MemoryHub.Path);

app.Run();

public partial class Program;
