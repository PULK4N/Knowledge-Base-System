using Microsoft.EntityFrameworkCore;
using SandboxModule.Persistence.Models;

namespace SandboxModule.Persistence;

public interface ISandboxModuleDbContext
{
    DbSet<HostActionRequestEntry> HostActionRequests { get; }
}
