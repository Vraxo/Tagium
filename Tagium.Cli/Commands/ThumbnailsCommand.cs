using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Thumbnails;
using System.Text.Json;

namespace Tagium.Cli.Commands;

public sealed class ThumbnailsCommand : AsyncCommand<ThumbnailsCommand.ThumbnailsSettings>
{
    private readonly LibraryService _library;
    private readonly ThumbnailService _thumbnails;

    public ThumbnailsCommand(LibraryService library, ThumbnailService thumbnails)
    {
        _library = library;
        _thumbnails = thumbnails;
    }

    public sealed class ThumbnailsSettings : CommandSettings
    {
        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, ThumbnailsSettings settings, CancellationToken cancellationToken)
    {
        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        List<FileEntry> files = await Task.Run(() => _library.GetFiles(null, false));
        List<FileEntry> missing = files.Where(f => !_thumbnails.HasThumbnail(f.Id, f.Hash)).ToList();

        if (missing.Count == 0)
        {
            if (settings.Json)
            {
                WriteJson(new { upToDate = true, generated = 0, failed = 0, cancelled = false });
                return 0;
            }

            AnsiConsole.MarkupLine("[green]Thumbnails are already up to date.[/]");
            return 0;
        }

        int processed = 0, failures = 0;

        if (settings.Json)
        {
            try
            {
                foreach (FileEntry file in missing)
                {
                    cts.Token.ThrowIfCancellationRequested();
                    try
                    {
                        await _thumbnails.GenerateThumbnailAsync(file, cancellationToken: cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch
                    {
                        failures++;
                    }

                    processed++;
                }

                WriteJson(new { upToDate = false, generated = processed - failures, failed = failures, cancelled = false });
                return failures > 0 ? 1 : 0;
            }
            catch (OperationCanceledException)
            {
                WriteJson(new { upToDate = false, generated = processed - failures, failed = failures, cancelled = true });
                return 2;
            }
        }

        try
        {
            await AnsiConsole.Progress()
                .AutoClear(false)
                .Columns(
                    new TaskDescriptionColumn(),
                    new ProgressBarColumn(),
                    new PercentageColumn(),
                    new ElapsedTimeColumn())
                .StartAsync(async ctx =>
                {
                    ProgressTask task = ctx.AddTask("Generating thumbnails", maxValue: missing.Count);
                    foreach (FileEntry file in missing)
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        try
                        {
                            await _thumbnails.GenerateThumbnailAsync(file, cancellationToken: cts.Token);
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch
                        {
                            failures++;
                        }

                        processed++;
                        task.Value = processed;
                        if (failures > 0)
                        {
                            task.Description = $"Generating thumbnails ({failures} failed)";
                        }
                    }
                });
        }
        catch (OperationCanceledException)
        {
            AnsiConsole.MarkupLine($"[yellow]Cancelled after {processed}/{missing.Count} thumbnail(s).[/]");
            return 2;
        }

        if (failures > 0)
        {
            AnsiConsole.MarkupLine($"[yellow]Generated {processed - failures} thumbnail(s); {failures} failed.[/] See the tagium-cli log in the logs folder for details.");
            return 1;
        }

        AnsiConsole.MarkupLine($"[green]Generated {processed} thumbnail(s).[/]");
        return 0;
    }

    private static void WriteJson(object payload) =>
        AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
}
