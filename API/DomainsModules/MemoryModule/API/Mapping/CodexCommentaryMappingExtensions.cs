using System.Text.Json;
using MemoryModule.Application.Commands;
using MemoryModule.Domain.Models;

namespace MemoryModule.API.Mapping;

public static class CodexCommentaryMappingExtensions
{
    public static void MapTo(
        this JsonElement payload,
        RecordCodexCommentaryCommand command
    )
    {
        command.ThreadId = new ThreadId(
            payload.GetProperty("session_id").GetGuid()
        );
        command.PromptId = new PromptId(
            payload.GetProperty("turn_id").GetGuid()
        );
        command.ItemId = payload.GetProperty("item_id").GetString()!;
        command.Text = payload.GetProperty("text").GetString()!;
    }
}
