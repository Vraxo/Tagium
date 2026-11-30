using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Files;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

/// <summary>tagium search "<query>" — run the library search DSL (tag:, rating:, ext:, missing:…).</summary>
public sealed class SearchCommand : AsyncCommand<SearchCommand.SearchSettings>
{
    private readonly LibraryService _library;

    public SearchCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class SearchSettings : CommandSettings
    {
        /// <summary>Query to run, e.g. "tag:wallpaper rating:>=4".</summary>
        [CommandArgument(0, "<query>")]
        public string Query { get; set; } = string.Empty;

        /// <summary>Maximum rows to print or emit (default 20).</summary>
        [CommandOption("-n|--limit <N>")]
        public int Limit { get; set; } = 20;

        /// <summary>Emit the matching entries as JSON instead of a table.</summary>
        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, SearchSettings settings, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.Query))
        {
            AnsiConsole.MarkupLine("[red]Provide a query, e.g. tagium search \"tag:wallpaper\".[/]");
            return 1;
        }

        if (settings.Limit <= 0)
        {
            AnsiConsole.MarkupLine("[red]--limit must be a positive number.[/]");
            return 1;
        }

        // GetFiles applies the configured sort; search text goes through the search DSL compiler.
        List<FileEntry> matches = await Task.Run(() => _library.GetFiles(settings.Query));
        int total = matches.Count;
        List<FileEntry> shown = matches.Take(settings.Limit).ToList();

        // The search path doesn't join tag names, so look them up for the displayed rows only.
        Dictionary<Guid, string> tags = shown.ToDictionary(
            file => file.Id,
            file => string.Join(", ", _library.GetTagsForFile(file.Id).Select(tag => tag.Name)));

        if (settings.Json)
        {
            var payload = shown.Select(file => new
            {
                path = file.Path,
                name = file.Name,
                sizeBytes = file.Size,
                dateAdded = file.DateAdded,
                modifiedTime = file.ModifiedTime,
                isMissing = file.IsMissing,
                rating = file.Rating,
                tags = tags[file.Id]
            });

            AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            Console.Error.WriteLine($"{shown.Count} of {total} match(es) shown.");
            return 0;
        }

        if (shown.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No files match.[/]");
            return 0;
        }

        Table table = new Table().Border(TableBorder.Rounded);
        table.AddColumn("#");
        table.AddColumn("Name");
        table.AddColumn(new TableColumn("Size").RightAligned());
        table.AddColumn("Rating");
        table.AddColumn("Tags");
        table.AddColumn("Path");

        for (int i = 0; i < shown.Count; i++)
        {
            FileEntry file = shown[i];
            table.AddRow(
                new Text((i + 1).ToString()),
                new Text(file.Name + (file.IsMissing ? " (missing)" : string.Empty)),
                new Text(CliHelpers.HumanizeBytes(file.Size)),
                new Text(file.Rating?.ToString() ?? "-"),
                new Text(tags[file.Id]),
                new Text(file.Path));
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine("[grey]{0} of {1} match(es) shown.[/]", shown.Count, total);
        return 0;
    }
}
