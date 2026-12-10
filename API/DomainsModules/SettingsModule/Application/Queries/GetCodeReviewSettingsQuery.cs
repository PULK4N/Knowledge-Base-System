using ActionModule.Shared;
using ActionModule.Shared.Models;
using SettingsModule.Application.DTOs;

namespace SettingsModule.Application.Queries;

/// <summary>
/// Reads the global settings by replaying the singleton settings aggregate; settings have no projection.
/// </summary>
public sealed class GetCodeReviewSettingsQuery(SettingsState settings) : Query<CodeReviewSettingsDto?>
{
    protected override async Task<CodeReviewSettingsDto?> ExecuteInternal(Executor executor)
    {
        var state = await settings.Get();
        return state is null ? null : new(state.CodeReviewBatchSize, state.CodeReviewTaskMessage);
    }
}
