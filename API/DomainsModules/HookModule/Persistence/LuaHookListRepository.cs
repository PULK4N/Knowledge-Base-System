using HookModule.Application.DTOs;
using HookModule.Application.Persistence;
using HookModule.Domain;
using HookModule.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace HookModule.Persistence;

public sealed class LuaHookListRepository(IHookModuleDbContext dbContext) : ILuaHookListRepository
{
    public Task<List<LuaHookListItemDto>> List(CancellationToken cancellationToken) =>
        dbContext.LuaHookListEntries
            .AsNoTracking()
            .OrderByDescending(entry => entry.UpdatedAt)
            .ThenBy(entry => entry.Name)
            .Select(entry => new LuaHookListItemDto(
                entry.HookId, entry.Name, entry.EventName, entry.IsEnabled, entry.UpdatedAt))
            .ToListAsync(cancellationToken);

    /// <summary>Replaces the hook's row with its latest state. An older state never overwrites a newer one.</summary>
    internal async Task Write(LuaHookStateData hook, long orderNumber, DateTime updatedAt)
    {
        var entry = await dbContext.LuaHookListEntries.FindAsync(hook.Id.Value);
        if (entry?.ProjectedOrderNumber > orderNumber)
            return;

        if (hook.IsDeleted)
        {
            if (entry is not null)
                dbContext.LuaHookListEntries.Remove(entry);
        }
        else
        {
            if (entry is null)
                dbContext.LuaHookListEntries.Add(
                    entry = new LuaHookListEntry { HookId = hook.Id.Value, Name = hook.Name, EventName = hook.EventName });
            entry.Name = hook.Name;
            entry.EventName = hook.EventName;
            entry.IsEnabled = hook.IsEnabled;
            entry.UpdatedAt = updatedAt;
            entry.ProjectedOrderNumber = orderNumber;
        }

        await dbContext.SaveChangesAsync(CancellationToken.None);
    }
}
