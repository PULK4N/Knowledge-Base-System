using System.Text.Json;
using MemoryModule.API.Mapping;
using MemoryModule.Application.Commands;
using MemoryModule.Domain.Models;

namespace MemoryModule.API.Tests;

public sealed class CodexCommentaryMappingTests
{
    [Fact]
    public void MapTo_MapsTheQueuedCommentaryRecord()
    {
        var sessionId = Guid.Parse("019fb72e-e0c3-7452-b32b-5bbf65433c98");
        var turnId = Guid.Parse("019fb72e-e3c3-7093-a89d-050d309ca4ac");
        var payload = JsonSerializer.SerializeToElement(
            new
            {
                hook_event_name = "Commentary",
                session_id = sessionId,
                turn_id = turnId,
                item_id = "item-2",
                text = "Checking the log"
            }
        );
        var command = new RecordCodexCommentaryCommand(null!)
        {
            ThreadId = default,
            PromptId = default,
            ItemId = string.Empty,
            Text = string.Empty
        };

        payload.MapTo(command);

        Assert.Equal(new ThreadId(sessionId), command.ThreadId);
        Assert.Equal(new PromptId(turnId), command.PromptId);
        Assert.Equal("item-2", command.ItemId);
        Assert.Equal("Checking the log", command.Text);
    }
}
