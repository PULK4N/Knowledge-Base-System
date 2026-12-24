using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;

namespace SharedModule.Mcp;

public static class McpServerBuilderExtensions
{
    /// <summary>
    /// Agents discover scripts from their policy. The scripts still call registered tools by name.
    /// </summary>
    public static IMcpServerBuilder WithEmptyToolList(this IMcpServerBuilder builder) =>
        builder.WithRequestFilters(filters => filters.AddListToolsFilter(
            _ => (_, _) => ValueTask.FromResult(new ListToolsResult { Tools = [] })
        ));

    /// <summary>
    /// Turns exceptions thrown by any tool into tool results that explain the
    /// failure and tell the calling model how to retry, instead of the SDK's
    /// generic "An error occurred invoking" message.
    /// </summary>
    public static IMcpServerBuilder WithToolErrorHandling(
        this IMcpServerBuilder builder
    ) =>
        builder.WithRequestFilters(
            filters => filters.AddCallToolFilter(McpToolErrorFilter.Wrap)
        );
}
