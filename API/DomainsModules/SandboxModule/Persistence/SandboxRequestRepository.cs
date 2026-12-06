using System.Data;
using Microsoft.EntityFrameworkCore;
using SandboxModule.Application;
using SandboxModule.Application.DTOs;
using SandboxModule.Application.Persistence;
using SandboxModule.Persistence.Models;
using SandboxModule.Shared;

namespace SandboxModule.Persistence;

public sealed class SandboxRequestRepository(ISandboxModuleDbContext dbContext) : ISandboxRequestRepository
{
    public async Task<List<HostActionRequestDto>> ListOpen(
        IReadOnlyCollection<string> repositoryPaths,
        CancellationToken cancellationToken = default
    )
    {
        if (repositoryPaths.Count == 0)
            return [];

        var entries = await dbContext.HostActionRequests
            .AsNoTracking()
            .Where(entry => entry.Status != HostActionRequestStatus.Completed
                && repositoryPaths.Contains(entry.RepositoryPath))
            .OrderBy(entry => entry.RequestedAt)
            .ThenBy(entry => entry.RequestId)
            .ToListAsync(cancellationToken);

        return entries.Select(entry => new HostActionRequestDto(
                entry.RequestId, entry.ProjectId, entry.ActionName, entry.RepositoryPath, entry.Shell, entry.Script,
                entry.Weight, entry.TimeoutSeconds, entry.Status, entry.RunnerId, entry.AgentId, entry.RequestedAt,
                ".sandbox/" + HostActionOutput.FolderName(entry.ActionName, entry.RequestId)))
            .ToList();
    }

    /// <summary>
    /// Replaces each request's row with its latest state, so replaying the same events gives the same
    /// rows. Completed rows stay, so an older state arriving late can never reopen a request.
    /// </summary>
    internal async Task Write(List<HostActionRequestUpdate> updates, CancellationToken cancellationToken = default)
    {
        if (updates.Count == 0)
            return;

        var context = dbContext as DbContext
            ?? throw new InvalidOperationException(
                $"{nameof(ISandboxModuleDbContext)} must be implemented by a {nameof(DbContext)}.");
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        var latest = updates
            .GroupBy(update => update.Request.Id.Value)
            .Select(group => group.MaxBy(update => update.OrderNumber)!)
            .ToList();
        var requestIds = latest.Select(update => update.Request.Id.Value).ToList();
        var current = await dbContext.HostActionRequests
            .Where(entry => requestIds.Contains(entry.RequestId))
            .ToDictionaryAsync(entry => entry.RequestId, cancellationToken);

        foreach (var update in latest)
        {
            if (current.TryGetValue(update.Request.Id.Value, out var existing))
            {
                if (existing.ProjectedOrderNumber > update.OrderNumber)
                    continue;
                dbContext.HostActionRequests.Remove(existing);
            }

            await dbContext.HostActionRequests.AddAsync(ToEntry(update), cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);

        foreach (var tracked in context.ChangeTracker.Entries<HostActionRequestEntry>().ToList())
            tracked.State = EntityState.Detached;
    }

    private static HostActionRequestEntry ToEntry(HostActionRequestUpdate update)
    {
        var request = update.Request;
        return new HostActionRequestEntry
        {
            RequestId = request.Id.Value,
            ProjectId = request.ProjectId.Value,
            ActionName = request.ActionName,
            RepositoryPath = request.RepositoryPath,
            Shell = request.Shell,
            Script = request.Script,
            Weight = request.Weight,
            TimeoutSeconds = request.Timeout.TotalSeconds,
            Status = request.Status,
            RunnerId = request.RunnerId.Value == Guid.Empty ? null : request.RunnerId.Value,
            AgentId = request.AgentId.Value,
            RequestedAt = request.RequestedAt,
            ProjectedOrderNumber = update.OrderNumber
        };
    }
}
