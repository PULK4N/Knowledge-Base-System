using ActionModule.Shared;
using IdentityModule.API.Authentication;
using IdentityModule.API.Executors;
using IdentityModule.Application.Executors;
using IdentityModule.Application.SessionKeys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ProjectModule.Application.Commands;
using ProjectModule.Shared;
using ProjectModule.Application.Commands;
using SandboxModule.Application.Commands;

namespace SandboxModule.Application.Tests;

public sealed class SandboxSessionKeyTests
{
    private readonly SessionKeyProtector _keys = new(new EphemeralDataProtectionProvider());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Bearer_key_populates_only_the_issued_claims(bool managed)
    {
        var world = await SandboxTestWorld.Create(false);
        var key = managed
            ? (await Issue(world).Execute(SandboxTestWorld.Administrator)).SessionKey
            : _keys.Protect(world.Agent.Id.Value);

        using var services = Services(world);
        var context = await Authenticate(services, key);
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
        var executor = await services.GetRequiredService<AccountExecutorProvider>().GetExecutor();

        Assert.True(context.User.Identity!.IsAuthenticated);
        Assert.Same(executor, await services.GetRequiredService<AccountExecutorProvider>().GetExecutor());
        Assert.Equal(world.Agent.Id, executor.Id);
        Assert.Equal(managed ? new SandboxSession(new ProjectId(world.ProjectId), new SandboxId(world.SandboxId))
            : null, executor.SandboxSession);
    }

    [Fact]
    public async Task Per_sandbox_reassignment_is_rejected_and_removal_invalidates_the_key()
    {
        var world = await SandboxTestWorld.Create(false);
        var key = await Issue(world).Execute(SandboxTestWorld.Administrator);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new UpdateSandboxCommand(world.Handler)
        {
            ProjectId = world.ProjectId, SandboxId = world.SandboxId, AgentId = world.OtherAgent.Id.Value,
            RepositoryPath = SandboxTestWorld.RepositoryPath
        }.WithUserOrigin().Execute(SandboxTestWorld.Administrator));
        await new RemoveSandboxCommand(world.Handler)
        {
            ProjectId = world.ProjectId, SandboxId = world.SandboxId
        }.WithUserOrigin().Execute(SandboxTestWorld.Administrator);

        using var services = Services(world);
        var context = await Authenticate(services, key.SessionKey);
        Assert.False(context.User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task Issuance_requires_an_administrator_and_matching_project()
    {
        var world = await SandboxTestWorld.Create(false);
        var command = Issue(world);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => command.Execute(world.Agent));
        command.ProjectId = Guid.NewGuid();
        await Assert.ThrowsAsync<InvalidOperationException>(() => command.Execute(SandboxTestWorld.Administrator));
    }

    [Theory]
    [InlineData("/api/sandboxes/supervisor/ready", true)]
    [InlineData("/api/sandbox/messages", true)]
    [InlineData("/api/projects", false)]
    [InlineData("/mcp", false)]
    public async Task Supervisor_executor_is_limited_to_the_issued_sandbox(string path, bool allowed)
    {
        var world = await SandboxTestWorld.Create(false);
        var session = new SandboxSession(new ProjectId(world.ProjectId), new SandboxId(world.SandboxId));
        using var services = Services(world);
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = path;
        context.Request.Headers.Authorization = $"Bearer {_keys.ProtectSupervisor(session)}";
        var result = await context.AuthenticateAsync();
        Assert.Equal(allowed, result.Succeeded);
        if (!allowed)
            return;

        context.User = result.Principal!;
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
        var executor = await services.GetRequiredService<AccountExecutorProvider>().GetExecutor();
        Assert.True(executor.IsSandboxSupervisor);
        Assert.Equal(session, executor.SandboxSession);
        Assert.False(executor.IsAdministrator);
        Assert.Empty(executor.Permissions);
        Assert.Null(context.User.FindFirst(IdentityAuthentication.AccountIdClaim));
    }

    private GenerateSandboxSessionKeyCommand Issue(SandboxTestWorld world) =>
        new(world.Projects, world.Handler, _keys) { ProjectId = world.ProjectId, SandboxId = world.SandboxId };

    private ServiceProvider Services(SandboxTestWorld world) =>
        new ServiceCollection().AddLogging().AddHttpContextAccessor().AddIdentityAuthentication()
            .AddSingleton(_keys).AddSingleton(world.Handler)
            .AddSingleton<ISandboxSessionValidator>(world.Projects)
            .AddSingleton<TemporaryExecutorProvider>().AddScoped<AccountExecutorReader>()
            .AddScoped<AccountExecutorProvider>().BuildServiceProvider();

    private static async Task<HttpContext> Authenticate(ServiceProvider services, string key)
    {
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers.Authorization = $"Bearer {key}";
        var result = await context.AuthenticateAsync();
        if (result.Principal is not null)
            context.User = result.Principal;
        return context;
    }
}
