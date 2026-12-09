using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Metadata;

namespace Tagium.Cli.Commands;

public sealed class RateCommand : AsyncCommand<RateCommand.RateSettings>
{
    private readonly LibraryService _library;
    private readonly FileRepository _files;
    private readonly ExifToolService _exifTool;

    public RateCommand(LibraryService library, FileRepository files, ExifToolService exifTool)
    {
        _library = library;
        _files = files;
        _exifTool = exifTool;
    }

    public sealed class RateSettings : CommandSettings
    {
        [CommandArgument(0, "<rating>")]
        public string Rating { get; set; } = string.Empty;

        [CommandArgument(1, "<file>")]
        public string[] Files { get; set; } = [];

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, RateSettings settings, CancellationToken cancellationToken)
    {
        if (!TryParseRating(settings.Rating, out int? rating, out string? error))
        {
            if (settings.Json)
            {
                CliHelpers.WriteJson(new { error });
            }
            else
            {
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(error!)}[/]");
            }

            return 1;
        }

        if (settings.Files.Length == 0)
        {
            if (settings.Json)
            {
                CliHelpers.WriteJson(new { error = "Provide at least one file." });
            }
            else
            {
                AnsiConsole.MarkupLine("[red]Provide at least one file.[/]");
            }

            return 1;
        }

        (List<FileEntry> resolved, List<string> unknown) = TagCliSupport.ResolveFiles(_files, settings.Files);
        if (unknown.Count > 0)
        {
            if (settings.Json)
            {
                CliHelpers.WriteJson(new { error = "Files not in the catalog; run tagium scan first.", unknown });
                return 1;
            }

            foreach (string path in unknown)
            {
                AnsiConsole.MarkupLine($"[red]Not in the catalog:[/] {Markup.Escape(path)}");
            }

            AnsiConsole.MarkupLine("[dim]Files are cataloged by scanning library roots; run tagium scan first.[/]");
            return 1;
        }

        List<FileEntry> toModify = resolved.Where(file => file.Rating != rating).ToList();
        int skipped = resolved.Count - toModify.Count;
        if (toModify.Count == 0)
        {
            if (settings.Json)
            {
                CliHelpers.WriteJson(new { updated = 0, skipped, rating, embeddedWritesFailed = 0 });
            }
            else
            {
                AnsiConsole.MarkupLine("[dim]Nothing to do — the files already have that rating.[/]");
            }

            return 0;
        }

        int failed = 0;
        void OnFailed(int batchFailed, FileSyncBatch batch) => failed += batchFailed;

        _library.TagSyncFailed += OnFailed;
        try
        {
            _library.SetRatings(toModify.Select(file => file.Id), rating);
            if (!settings.Json)
            {
                string summary = rating is null
                    ? $"[green]Cleared the rating[/] on {toModify.Count} file(s)"
                    : $"[green]Rated[/] {toModify.Count} file(s) {rating}/5";
                if (skipped > 0)
                {
                    summary += $" ({skipped} already there)";
                }

                AnsiConsole.MarkupLine(summary);
            }

            int embeddedWritesFailed = await TagCliSupport.WaitForWritebackAsync(_library, toModify.Count, () => failed, _exifTool.IsEnabled, settings.Json);
            if (settings.Json)
            {
                CliHelpers.WriteJson(new { updated = toModify.Count, skipped, rating, embeddedWritesFailed });
                return 0;
            }

            return 0;
        }
        finally
        {
            _library.TagSyncFailed -= OnFailed;
        }
    }

    private static bool TryParseRating(string input, out int? rating, out string? error)
    {
        string trimmed = input.Trim().ToLowerInvariant();
        if (trimmed is "none" or "clear")
        {
            rating = null;
            error = null;
            return true;
        }

        if (trimmed.Length == 1 && trimmed[0] is >= '1' and <= '5')
        {
            rating = trimmed[0] - '0';
            error = null;
            return true;
        }

        rating = null;
        error = $"Rating must be 1-5 or 'none' to clear, got '{input}'.";
        return false;
    }
}
