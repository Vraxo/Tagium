using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Files;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class SearchCommand : AsyncCommand<SearchCommand.SearchSettings>
{
    private readonly LibraryService _library;

    public SearchCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class SearchSettings : CommandSettings
    {
        [CommandArgument(0, "[query]")]
        public string? Query { get; set; }

        [CommandOption("-n|--limit <N>")]
        public int Limit { get; set; } = 20;

        [CommandOption("--folder <path>")]
        public string? Folder { get; set; }

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, SearchSettings settings, CancellationToken cancellationToken)
    {
        bool folderMode = !string.IsNullOrWhiteSpace(settings.Folder);
        string? folderPath = null;
        if (folderMode)
        {
            if (!string.IsNullOrWhiteSpace(settings.Query))
            {
                AnsiConsole.MarkupLine("[red]--folder cannot be combined with a query.[/]");
                return 1;
            }

            try
            {
                folderPath = Path.GetFullPath(settings.Folder!);
            }
            catch (Exception)
            {
                AnsiConsole.MarkupLine($"[red]Invalid folder path '{Markup.Escape(settings.Folder!)}'.[/]");
                return 1;
            }

            if (!Directory.Exists(folderPath))
            {
                AnsiConsole.MarkupLine($"[red]Folder does not exist:[/] {Markup.Escape(folderPath)}");
                return 1;
            }
        }
        else if (string.IsNullOrWhiteSpace(settings.Query))
        {
            AnsiConsole.MarkupLine("[red]Provide a query, e.g. tagium search \"tag:wallpaper\", or --folder <path>.[/]");
            return 1;
        }

        if (settings.Limit <= 0)
        {
            AnsiConsole.MarkupLine("[red]--limit must be a positive number.[/]");
            return 1;
        }

        List<FileEntry> matches = await Task.Run(() => _library.GetFiles(folderMode ? null : settings.Query, false, folderPath));
        int total = matches.Count;
        List<FileEntry> shown = matches.Take(settings.Limit).ToList();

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
