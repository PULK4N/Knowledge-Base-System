using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using TaskModule.Domain;

namespace TaskModule.Persistence;

public sealed class SequenceListProjector(ISequenceWriter writer) : IProjector
{
    public Task Update(List<StateInfo> stateInfos)
    {
        var entries = new List<SequenceEntry>();
        foreach (var stateInfo in stateInfos)
        {
            if (stateInfo.StateData is not TaskStateData { CurrentStepNumber: > 0 } taskStateData)
                continue;

            entries.Add(new SequenceEntry
            {
                Id = taskStateData.Id.Value,
                ProjectId = taskStateData.ProjectId.Value,
                Name = taskStateData.Name,
                CurrentStepNumber = taskStateData.CurrentStepNumber,
                StepCount = taskStateData.Steps.Count,
                IsCompleted = taskStateData.Status is TaskRunStatus.Completed or TaskRunStatus.Failed,
                IsFailed = taskStateData.Status == TaskRunStatus.Failed,
                CreatedAt = taskStateData.CreatedAt,
                UpdatedAt = stateInfo.LastUpdateTimestamp,
                ProjectedOrderNumber = stateInfo.CurrentOrderNumber
            });
        }
        return writer.Write(entries);
    }
}
