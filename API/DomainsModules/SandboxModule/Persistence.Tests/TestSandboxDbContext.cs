using Microsoft.EntityFrameworkCore;
using SandboxModule.Persistence.Models;

namespace SandboxModule.Persistence.Tests;

internal sealed class TestSandboxDbContext(DbContextOptions<TestSandboxDbContext> options)
    : DbContext(options), ISandboxModuleDbContext
{
    public DbSet<HostActionRequestEntry> HostActionRequests => Set<HostActionRequestEntry>();

    public static TestSandboxDbContext Create()
    {
        var context = new TestSandboxDbContext(new DbContextOptionsBuilder<TestSandboxDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options);
        context.Database.OpenConnection();
        context.Database.EnsureCreated();
        return context;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<HostActionRequestEntry>(request =>
        {
            request.ToTable("HostActionRequests");
            request.HasKey(entry => entry.RequestId);
            request.Property(entry => entry.Weight).HasConversion<string>();
            request.Property(entry => entry.Status).HasConversion<string>();
        });
}
