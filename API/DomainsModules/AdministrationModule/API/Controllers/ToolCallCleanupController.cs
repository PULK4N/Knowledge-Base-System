using System.Globalization;
using System.Text.RegularExpressions;
using ActionModule.API;
using ActionModule.Shared;
using AdministrationModule.Application.Commands.ToolCalls;
using AdministrationModule.Application.DTOs.ToolCalls;
using AdministrationModule.Application.Queries.ToolCalls;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AdministrationModule.API.Controllers;

[ApiController]
[Route("api/administration/tool-calls")]
public sealed partial class ToolCallCleanupController(
    IExecutorProvider executorProvider
) : ActionController(executorProvider)
{
    /// <param name="before">Cutoff as an ISO time; events before it are exported.</param>
    /// <param name="label">The chosen date as dd.MM.yyyy, used only in the file name.</param>
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery, BindRequired] DateTimeOffset before,
        [FromQuery] string? label,
        [FromServices] ExportToolCallEventsQuery query
    )
    {
        query.Before = before.UtcDateTime;
        var zip = await Execute(query);

        return File(
            zip,
            "application/zip",
            $"tool-calls-before-{FileLabel(label, before)}.zip"
        );
    }

    [HttpDelete]
    public async Task<ActionResult<ToolCallCleanupResult>> Delete(
        [FromQuery, BindRequired] DateTimeOffset before,
        [FromServices] DeleteToolCallEventsCommand command
    )
    {
        command.Before = before.UtcDateTime;

        return Ok(await Execute(command));
    }

    private static string FileLabel(string? label, DateTimeOffset before) =>
        label is not null && EuDate().IsMatch(label)
            ? label
            : before.UtcDateTime.ToString(
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture
            );

    [GeneratedRegex(@"^\d{2}\.\d{2}\.\d{4}$")]
    private static partial Regex EuDate();
}
