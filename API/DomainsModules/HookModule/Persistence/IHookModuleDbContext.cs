using HookModule.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace HookModule.Persistence;

public interface IHookModuleDbContext
{
    DbSet<LuaHookListEntry> LuaHookListEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
