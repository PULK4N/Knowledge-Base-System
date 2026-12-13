using System.ComponentModel.DataAnnotations;
using ActionModule.API;
using ActionModule.Shared;
using ActionModule.Shared.Models;
using MemoryModule.Application.DTOs;
using MemoryModule.Application.Queries;
using MemoryModule.Application.Queries.Prompts;
using MemoryModule.API.Requests;
using Microsoft.AspNetCore.Mvc;

namespace MemoryModule.API.Controllers;

[ApiController]
[Route("api/memories")]
public sealed class MemoriesController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MemorySummaryDto>>> List(
        [FromServices] SearchMemoriesQuery query,
        [FromQuery] ListMemoriesRequest request
    )
    {
        Map(request, query);

        return Ok(await Execute(query));
    }

    [HttpGet("hybrid-search")]
    public async Task<ActionResult<PagedResult<MemorySummaryDto>>> HybridSearch(
        [FromServices] HybridSearchMemoriesQuery query,
        [FromQuery] HybridSearchMemoriesRequest request
    )
    {
        Map(request, query);

        return Ok(await Execute(query));
    }

    [HttpGet("models")]
    public async Task<ActionResult<List<string>>> GetModels(
        [FromServices] GetMemoryModelsQuery query
    ) =>
        Ok(await Execute(query));

    [HttpGet("tool-calls")]
    public async Task<
        ActionResult<PagedResult<MemoryToolCallSearchItemDto>>
    > SearchToolCalls(
        [FromServices] SearchMemoryToolCallsQuery query,
        [FromQuery] SearchMemoryToolCallsRequest request
    )
    {
        Map(request, query);

        return Ok(await Execute(query));
    }

    [HttpGet("search")]
    public async Task<ActionResult<MemorySearchQueryResult>> Search(
        [FromQuery, Required] string searchText,
        [FromQuery, Required] List<string> keywords,
        [FromServices] SearchMemoryQuery query,
        [FromQuery, Range(
            SearchMemoryQuery.MinimumMaximumTokens,
            SearchMemoryQuery.MaximumMaximumTokens
        )]
            int maxTokens = SearchMemoryQuery.DefaultMaximumTokens,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null
    )
    {
        query.SearchText = searchText;
        query.Keywords = keywords;
        query.MaxTokens = maxTokens;
        query.From = from;
        query.To = to;

        return Ok(await Execute(query));
    }

    [HttpGet("{memoryId:guid}/conversation")]
    public async Task<ActionResult<MemoryConversationDto>> GetConversation(
        Guid memoryId,
        [FromServices] GetMemoryConversationQuery query
    )
    {
        query.MemoryId = memoryId;
        var result = await Execute(query);

        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{memoryId:guid}/prompts")]
    public async Task<ActionResult<MemoryPromptWindowResult>> GetPromptWindow(
        Guid memoryId,
        [FromServices] GetMemoryPromptWindowQuery query,
        [FromQuery] Guid? promptId = null,
        [FromQuery, Range(0, GetMemoryPromptWindowQuery.MaximumPromptsPerDirection)]
            int before = 1,
        [FromQuery, Range(0, GetMemoryPromptWindowQuery.MaximumPromptsPerDirection)]
            int after = 1,
        [FromQuery, Range(
            GetMemoryPromptWindowQuery.MinimumMaximumTokens,
            GetMemoryPromptWindowQuery.MaximumMaximumTokens
        )]
            int maxTokens = GetMemoryPromptWindowQuery.DefaultMaximumTokens
    )
    {
        query.MemoryId = memoryId;
        query.PromptId = promptId ?? Guid.Empty;
        query.Before = before;
        query.After = after;
        query.MaxTokens = maxTokens;

        var result = await Execute(query);

        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{memoryId:guid}/prompts/light")]
    public async Task<ActionResult<MemoryLightConversationDto>> GetLightConversation(
        Guid memoryId,
        [FromServices] GetMemoryLightConversationQuery query
    )
    {
        query.MemoryId = memoryId;
        var result = await Execute(query);

        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{memoryId:guid}/prompts/{promptId:guid}/tools")]
    public async Task<ActionResult<List<MemoryPromptToolCallDto>>> GetPromptToolCalls(
        Guid memoryId,
        Guid promptId,
        [FromServices] GetMemoryPromptToolCallsQuery query
    )
    {
        query.MemoryId = memoryId;
        query.PromptId = promptId;
        var result = await Execute(query);

        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{memoryId:guid}/prompts/{promptId:guid}/hooks")]
    public async Task<ActionResult<List<MemoryPromptHookDto>>> GetPromptHooks(
        Guid memoryId,
        Guid promptId,
        [FromServices] GetMemoryPromptHooksQuery query
    )
    {
        query.MemoryId = memoryId;
        query.PromptId = promptId;
        var result = await Execute(query);

        return result is null ? NotFound() : Ok(result);
    }

    private static void Map(
        MemorySummarySearchRequest request,
        SearchMemoriesQuery query
    )
    {
        query.Page = request.Page;
        query.PageSize = request.PageSize;
        query.Search = request.Search;
        query.HasSummary = request.HasSummary;
        query.MinimumPromptCount = request.MinimumPromptCount;
        query.ActiveFrom = request.ActiveFrom;
        query.ActiveTo = request.ActiveTo;
        query.Model = request.Model;
        query.SortBy = request.SortBy;
        query.SortDirection = request.SortDirection;
    }

    private static void Map(
        SearchMemoryToolCallsRequest request,
        SearchMemoryToolCallsQuery query
    )
    {
        query.Page = request.Page;
        query.PageSize = request.PageSize;
        query.Search = request.Search;
        query.ToolName = request.ToolName;
        query.MemoryId = request.MemoryId;
        query.ThreadId = request.ThreadId;
        query.PromptId = request.PromptId;
        query.InputKeywords = WithoutBlankKeywords(request.InputKeywords);
        query.OutputKeywords = WithoutBlankKeywords(request.OutputKeywords);
        query.SortBy = request.SortBy;
        query.SortDirection = request.SortDirection;
    }

    private static void Map(
        HybridSearchMemoriesRequest request,
        HybridSearchMemoriesQuery query
    )
    {
        query.Page = request.Page;
        query.PageSize = request.PageSize;
        query.Search = request.Query;
        query.Keywords = WithoutBlankKeywords(request.Keywords);
        query.Model = request.Model;
        query.HasSummary = request.HasSummary;
        query.MinimumPromptCount = request.MinimumPromptCount;
        query.ActiveFrom = request.ActiveFrom;
        query.ActiveTo = request.ActiveTo;
        query.SortBy = request.SortBy;
        query.SortDirection = request.SortDirection;
    }

    private static List<string> WithoutBlankKeywords(List<string> keywords) =>
        keywords
            .Where(keyword => !string.IsNullOrWhiteSpace(keyword))
            .Select(keyword => keyword.Trim())
            .ToList();
}
