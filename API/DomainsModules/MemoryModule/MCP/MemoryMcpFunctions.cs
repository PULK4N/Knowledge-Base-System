using System.ComponentModel;
using ActionModule.Shared.Models;
using MemoryModule.Application.Commands;
using MemoryModule.Application.DTOs;
using MemoryModule.Application.Models;
using MemoryModule.Application.Queries;
using MemoryModule.Domain.Models;
using MemoryModule.Persistence.Interfaces;
using Microsoft.Extensions.AI;

namespace MemoryModule.MCP;

public static class MemoryMcpFunctions
{
    private const int TimeSearchPageSize = 10;
    private const int ToolCallSearchPageSize = 10;
    private const int DefaultToolCallPayloadLength = 4000;
    private const int MaximumToolCallPayloadLength = 100_000;
    private const string FromDescription =
        "Start of the range as an ISO 8601 timestamp, for example 2026-10-16T08:00:00Z. A timestamp without a zone is read as UTC.";
    private const string ToDescription =
        "End of the range as an ISO 8601 timestamp, for example 2026-10-16T18:00:00Z. A timestamp without a zone is read as UTC.";
    private const string ModelDescription =
        "Optional exact model name, as returned by memory_models_list. Omit it to search every model.";

    public static List<AIFunction> Create() =>
        [
            CreateFunction(
                (Func<
                    IServiceProvider,
                    string,
                    List<string>,
                    int,
                    DateTime?,
                    DateTime?,
                    string?,
                    Task<MemorySearchQueryResult>
                >)Search,
                "memory_search",
                "Searches chat memories. Two separate inputs: query is a meaningful sentence and drives semantic vector matching, while keywords are the words a memory must all contain for full-text matching. Optional from and to limit matches to text written in that time range. Optional model limits matches to prompts answered by that model; chat summaries have no model and are then left out. Returns distinct relevant sessions within a bounded token budget."
            ),
            CreateFunction(
                (Func<
                    IServiceProvider,
                    DateTime?,
                    DateTime?,
                    int,
                    int,
                    string?,
                    Task<PagedResult<MemorySummaryDto>>
                >)SearchByTime,
                "memory_search_by_time",
                "Finds chat memories that were active within a time range, newest activity first. A memory matches when its chat overlaps the range: it ended at or after 'from' and started at or before 'to'. Omit either bound to leave that side open. Optional model keeps memories with at least one prompt answered by that model. Returns each memory's ID, thread ID, title, summary, prompt count, models, and timestamps."
            ),
            CreateFunction(
                (Func<IServiceProvider, Task<List<string>>>)GetModels,
                "memory_models_list",
                "Lists the model names recorded on chat memory prompts, for the model filter of memory_search and memory_search_by_time. The list is cached for up to four hours."
            ),
            CreateFunction(
                (Func<
                    IServiceProvider,
                    Guid,
                    int,
                    int,
                    bool,
                    Task<MemoryConversationTextResult>
                >)GetConversationText,
                "memory_conversation_get",
                "Gets the chat text of one memory in conversation order, without raw hook payloads. Returns at most 'limit' messages starting at 'offset', plus the total message count and whether more messages follow. Page through a long chat by increasing offset. Set includeProgressComments to also get, in a separate commentaries list, the progress comments the agent wrote during the prompts of the returned messages."
            ),
            CreateFunction(
                (Func<
                    IServiceProvider,
                    Guid,
                    Guid?,
                    int,
                    int,
                    int,
                    bool,
                    Task<MemoryPromptWindowResult?>
                >)GetPromptWindow,
                "memory_prompt_window_get",
                "Gets the prompts around one prompt of a memory, such as a memory_search hit: the anchor prompt with up to 'before' prompts above it and 'after' prompts below it, each with its hook records. Prompts nearest the anchor are kept first when the text exceeds maxTokens. Without promptId the anchor is the latest prompt. Returns whether more prompts exist before and after the window. Set includeProgressComments to also get each prompt's progress comments, written by the agent during the turn, in a separate commentaries list."
            ),
            CreateFunction(
                (Func<
                    IServiceProvider,
                    List<string>?,
                    List<string>?,
                    Guid?,
                    Guid?,
                    Guid?,
                    string?,
                    int,
                    int,
                    int,
                    Task<PagedResult<MemoryToolCallSearchMcpItem>>
                >)SearchToolCalls,
                "memory_tool_call_search",
                "Full-text search over recorded tool calls, with the tool input and the tool output searched separately. inputKeywords must all appear in the tool input, such as a command, file path, or query; outputKeywords must all appear in the tool output, such as an error message. Optional memoryId or threadId limit the search to one chat, promptId to one prompt, and toolName to tool names containing that text. With keywords, the most relevant calls come first; otherwise the newest come first. Each result has its memory, thread, and prompt IDs and the payload with tool_input and tool_response, cut to payloadLength characters."
            ),
            CreateFunction(
                (Func<
                    IServiceProvider,
                    string,
                    List<MemoryRelatedEntityDto>?,
                    Guid?,
                    Task<MemoryCommandResult>
                >)AddSummary,
                "memory_summary_add",
                "Adds or replaces the summary of the current chat's memory. Write a summary with IDs of entities created or updated during this session. Exclude entities only read, consulted, or used. Related entities accumulate across summaries as a deduplicated set; an omitted or empty list preserves existing references."
            )
        ];

    private static AIFunction CreateFunction(
        Delegate method,
        string name,
        string description
    ) =>
        AIFunctionFactory.Create(
            method,
            new AIFunctionFactoryOptions
            {
                Name = name,
                Description = description,
                ConfigureParameterBinding = parameter =>
                    parameter.Name is "sessionId"
                        ? new AIFunctionFactoryOptions.ParameterBindingOptions
                        {
                            ExcludeFromSchema = true
                        }
                        : default
            }
        );

    private static Task<MemorySearchQueryResult> Search(
        IServiceProvider services,
        [Description("A meaningful sentence describing what you need. Only the semantic vector match reads it.")]
        string query,
        [Description("Words that must all appear in a matching record. Every word is required, so pass only the distinctive terms, and include common words only when the exact wording matters. If semantic search is turned off, only these words are searched, and records with some of them follow those with all.")]
        List<string> keywords,
        int maxTokens = SearchMemoryQuery.DefaultMaximumTokens,
        [Description(FromDescription)]
        DateTime? from = null,
        [Description(ToDescription)]
        DateTime? to = null,
        [Description(ModelDescription)]
        string? model = null
    ) =>
        MemoryMcpActionExecutor.ExecuteQuery<
            SearchMemoryQuery,
            MemorySearchQueryResult
        >(
            services,
            search =>
            {
                search.SearchText = query;
                search.Keywords = keywords;
                search.MaxTokens = maxTokens;
                search.From = from;
                search.To = to;
                search.Model = model;
            }
        );

    private static Task<PagedResult<MemorySummaryDto>> SearchByTime(
        IServiceProvider services,
        [Description(FromDescription)]
        DateTime? from = null,
        [Description(ToDescription)]
        DateTime? to = null,
        int page = Pagination.DefaultPage,
        [Description("Memories per page, from 1 to 100.")]
        int pageSize = TimeSearchPageSize,
        [Description(ModelDescription)]
        string? model = null
    ) =>
        MemoryMcpActionExecutor.ExecuteQuery<
            SearchMemoriesQuery,
            PagedResult<MemorySummaryDto>
        >(
            services,
            search =>
            {
                search.ActiveFrom = from;
                search.ActiveTo = to;
                search.Page = page;
                search.PageSize = pageSize;
                search.Model = model;
                search.SortBy = MemorySummarySortField.LastActivity;
                search.SortDirection = SortDirection.Descending;
            }
        );

    private static async Task<
        PagedResult<MemoryToolCallSearchMcpItem>
    > SearchToolCalls(
        IServiceProvider services,
        [Description("Words that must all appear in the tool input. Pass only distinctive terms.")]
        List<string>? inputKeywords = null,
        [Description("Words that must all appear in the tool output. Pass only distinctive terms.")]
        List<string>? outputKeywords = null,
        [Description("Optional memory ID of one chat, as returned by memory_search or memory_search_by_time.")]
        Guid? memoryId = null,
        [Description("Optional thread (session) ID of one chat.")]
        Guid? threadId = null,
        [Description("Optional prompt ID, to search the tool calls of one prompt.")]
        Guid? promptId = null,
        [Description("Optional text the tool name must contain, for example Bash or skill_get.")]
        string? toolName = null,
        int page = Pagination.DefaultPage,
        [Description("Tool calls per page, from 1 to 100.")]
        int pageSize = ToolCallSearchPageSize,
        [Description("Maximum payload characters returned per tool call, from 1 to 100000.")]
        int payloadLength = DefaultToolCallPayloadLength
    )
    {
        if (payloadLength is < 1 or > MaximumToolCallPayloadLength)
            throw new ArgumentOutOfRangeException(
                nameof(payloadLength),
                $"payloadLength must be from 1 to {MaximumToolCallPayloadLength}."
            );

        var result = await MemoryMcpActionExecutor.ExecuteQuery<
            SearchMemoryToolCallsQuery,
            PagedResult<MemoryToolCallSearchItemDto>
        >(
            services,
            search =>
            {
                search.InputKeywords = WithoutBlankKeywords(inputKeywords);
                search.OutputKeywords = WithoutBlankKeywords(outputKeywords);
                search.MemoryId = memoryId;
                search.ThreadId = threadId;
                search.PromptId = promptId;
                search.ToolName = toolName;
                search.Page = page;
                search.PageSize = pageSize;
                search.SortBy = MemoryToolCallSortField.Relevance;
                search.SortDirection = SortDirection.Descending;
            }
        );

        return result.Map(
            toolCall => MemoryToolCallSearchMcpItem.FromDto(
                toolCall,
                payloadLength
            )
        );
    }

    private static List<string> WithoutBlankKeywords(List<string>? keywords) =>
        keywords?
            .Where(keyword => !string.IsNullOrWhiteSpace(keyword))
            .ToList()
        ?? [];

    private static Task<List<string>> GetModels(IServiceProvider services) =>
        MemoryMcpActionExecutor.ExecuteQuery<
            GetMemoryModelsQuery,
            List<string>
        >(services, _ => { });

    private static Task<MemoryConversationTextResult> GetConversationText(
        IServiceProvider services,
        [Description("The memory ID returned by memory_search or memory_search_by_time.")]
        Guid memoryId,
        [Description("Maximum number of messages to return, from 1 to 100.")]
        int limit = GetMemoryConversationTextQuery.DefaultLimit,
        [Description("Number of messages to skip from the start of the chat.")]
        int offset = 0,
        [Description("Also return the agent's progress comments written during each turn. Offset and limit count them only when this is set.")]
        bool includeProgressComments = false
    ) =>
        MemoryMcpActionExecutor.ExecuteQuery<
            GetMemoryConversationTextQuery,
            MemoryConversationTextResult
        >(
            services,
            query =>
            {
                query.MemoryId = memoryId;
                query.Limit = limit;
                query.Offset = offset;
                query.IncludeProgressComments = includeProgressComments;
            }
        );

    private static Task<MemoryPromptWindowResult?> GetPromptWindow(
        IServiceProvider services,
        [Description("The memory ID returned by memory_search or memory_search_by_time.")]
        Guid memoryId,
        [Description("The anchor prompt, such as the promptId of a memory_search hit. Omit for the latest prompt.")]
        Guid? promptId = null,
        [Description("Prompts to return before the anchor, from 0 to 10.")]
        int before = 1,
        [Description("Prompts to return after the anchor, from 0 to 10.")]
        int after = 1,
        [Description("Approximate token budget for the returned text, from 128 to 4000.")]
        int maxTokens = GetMemoryPromptWindowQuery.DefaultMaximumTokens,
        [Description("Also return the agent's progress comments written during each turn.")]
        bool includeProgressComments = false
    ) =>
        MemoryMcpActionExecutor.ExecuteQuery<
            GetMemoryPromptWindowQuery,
            MemoryPromptWindowResult?
        >(
            services,
            query =>
            {
                query.MemoryId = memoryId;
                query.PromptId = promptId ?? Guid.Empty;
                query.Before = before;
                query.After = after;
                query.MaxTokens = maxTokens;
                query.IncludeProgressComments = includeProgressComments;
            }
        );

    /// <summary>
    /// The chat comes from <paramref name="sessionId"/>, which is hidden from
    /// the schema and filled in by the agent plugin's PreToolUse hook, so the
    /// model never has to know or type its own session ID.
    /// </summary>
    private static Task<MemoryCommandResult> AddSummary(
        IServiceProvider services,
        string summary,
        [Description("Entities created or updated in this session, each with its type and ID; exclude entities only read, consulted, or used.")]
        List<MemoryRelatedEntityDto>? relatedEntities = null,
        Guid? sessionId = null
    ) =>
        MemoryMcpActionExecutor.ExecuteCommand<AddChatSummaryCommand, MemoryCommandResult>(
            services,
            command =>
            {
                command.ThreadId = new ThreadId(
                    sessionId
                        ?? throw new ArgumentException(
                            "memory_summary_add did not receive the chat session. "
                            + "The MCP Knowledge Base plugin adds it to the call, so use the tool with the plugin enabled."
                        )
                );
                command.Summary = summary;
                command.RelatedEntities = relatedEntities ?? [];
            }
        );
}
