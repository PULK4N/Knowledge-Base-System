using ActionModule.Shared;
using ActionModule.Shared.Models;
using AdministrationModule.Application.Persistence.ToolCalls;
using AdministrationModule.Application.Services.ToolCalls;

namespace AdministrationModule.Application.Queries.ToolCalls;

/// <summary>
/// Returns a zip of the tool call events before <see cref="Before"/>. The zip is written to a temporary
/// file that is deleted when the returned stream is closed, because ZipArchive writes synchronously and
/// the HTTP response body accepts only asynchronous writes.
/// </summary>
public sealed class ExportToolCallEventsQuery(
    IToolCallCleanupRepository repository
) : Query<Stream>
{
    public DateTime Before { get; set; }

    public override Task<bool> IsAuthorized(Executor executor) =>
        Task.FromResult(executor.IsAdministrator);

    protected override async Task<Stream> ExecuteInternal(Executor executor)
    {
        var file = new FileStream(
            Path.GetTempFileName(),
            FileMode.Create,
            FileAccess.ReadWrite,
            FileShare.None,
            bufferSize: 81920,
            FileOptions.Asynchronous | FileOptions.DeleteOnClose
        );

        try
        {
            await ToolCallExportWriter.Write(
                repository.ReadToolCallEvents(Before, CancellationToken.None),
                file,
                CancellationToken.None
            );
            file.Position = 0;

            return file;
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }
    }
}
