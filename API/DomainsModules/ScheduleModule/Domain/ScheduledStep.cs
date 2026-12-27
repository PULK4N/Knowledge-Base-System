using System.Collections.Immutable;

namespace ScheduleModule.Domain;

public sealed record ScheduledStep(ImmutableArray<ScheduledAgent> Agents, ImmutableArray<ScheduledScript> Scripts);
