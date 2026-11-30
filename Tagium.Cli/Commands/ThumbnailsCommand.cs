using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Thumbnails;

namespace Tagium.Cli.Commands;

/// <summary>tagium thumbnails — pre-generate thumbnails for every file that has none.</summary>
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
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, ThumbnailsSettings settings, CancellationToken cancellationToken)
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
            AnsiConsole.MarkupLine("[green]Thumbnails are already up to date.[/]");
            return 0;
        }

        int processed = 0, failures = 0;

        try
        {
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots)
                .StartAsync("Generating thumbnails…", async ctx =>
                {
                    foreach (FileEntry file in missing)
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        ctx.Status = $"Generating thumbnails… {processed + 1}/{missing.Count}";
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
                });
        }
        catch (OperationCanceledException)
        {
            AnsiConsole.MarkupLine($"[yellow]Cancelled after {processed}/{missing.Count} thumbnail(s).[/]");
            return 2;
        }

        if (failures > 0)
        {
            AnsiConsole.MarkupLine($"[yellow]Generated {processed - failures} thumbnail(s); {failures} failed.[/] See tagium-cli.log for details.");
            return 1;
        }

        AnsiConsole.MarkupLine($"[green]Generated {processed} thumbnail(s).[/]");
        return 0;
    }
}
