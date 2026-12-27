using ActionModule.Persistence;
using ActionModule.Shared.Models;
using EventSourcing.Persistence;
using Microsoft.EntityFrameworkCore;
using TaskModule.Application.DTOs;
using TaskModule.Application.Queries;
using TaskModule.Persistence;

namespace PostgreSqlModule;

internal sealed class PostgreSqlSequenceRepository(EventSourcingDbContext context) : ISequenceList, ISequenceWriter
{
    public Task<PagedResult<SequenceSummary>> Search(EntityQuery<SequenceFilters, SequenceSort> request) =>
        EntityQueryExecutor.Execute(context.Set<SequenceEntry>(), request, new SequenceQueryProfile());

    public async Task Write(List<SequenceEntry> entries)
    {
        if (entries.Count == 0)
            return;
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync()
            : null;
        foreach (var entry in entries.OrderBy(entry => entry.Id))
        {
            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "TaskSequences"
                    ("Id", "ProjectId", "Name", "CurrentStepNumber", "StepCount", "IsCompleted", "IsFailed",
                     "CreatedAt", "UpdatedAt", "ProjectedOrderNumber")
                VALUES ({entry.Id}, {entry.ProjectId}, {entry.Name}, {entry.CurrentStepNumber}, {entry.StepCount},
                        {entry.IsCompleted}, {entry.IsFailed}, {entry.CreatedAt}, {entry.UpdatedAt}, {entry.ProjectedOrderNumber})
                ON CONFLICT ("Id") DO UPDATE SET
                    "ProjectId" = EXCLUDED."ProjectId", "Name" = EXCLUDED."Name",
                    "CurrentStepNumber" = EXCLUDED."CurrentStepNumber", "StepCount" = EXCLUDED."StepCount",
                    "IsCompleted" = EXCLUDED."IsCompleted", "IsFailed" = EXCLUDED."IsFailed",
                    "CreatedAt" = EXCLUDED."CreatedAt",
                    "UpdatedAt" = EXCLUDED."UpdatedAt", "ProjectedOrderNumber" = EXCLUDED."ProjectedOrderNumber"
                WHERE "TaskSequences"."ProjectedOrderNumber" <= EXCLUDED."ProjectedOrderNumber"
                """);
        }
        if (transaction is not null)
            await transaction.CommitAsync();
    }
}
