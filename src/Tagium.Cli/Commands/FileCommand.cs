using System.Globalization;
using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Files;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class FileCommand : Command<FileCommand.FileSettings>
{
    private readonly LibraryService _library;
    private readonly FileRepository _files;

    public FileCommand(LibraryService library, FileRepository files)
    {
        _library = library;
        _files = files;
    }

    public sealed class FileSettings : CommandSettings
    {
        [CommandArgument(0, "<path>")]
        public string FilePath { get; set; } = string.Empty;

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, FileSettings settings, CancellationToken cancellationToken)
    {
        (List<FileEntry> resolved, List<string> unknown) = TagCliSupport.ResolveFiles(_files, [settings.FilePath]);
        if (resolved.Count == 0)
        {
            AnsiConsole.MarkupLine($"[red]Not in the catalog:[/] {Markup.Escape(unknown[0])}");
            AnsiConsole.MarkupLine("[dim]Files are cataloged by scanning library roots; run tagium scan first.[/]");
            return 1;
        }

        FileEntry file = resolved[0];
        List<string> tagNames = _library.GetTagsForFile(file.Id).Select(tag => tag.Name).ToList();
        string[] tags = [.. tagNames];

        if (settings.Json)
        {
            var payload = new
            {
                id = file.Id,
                path = file.Path,
                name = file.Name,
                hash = file.Hash,
                size = file.Size,
                dateAdded = file.DateAdded,
                modifiedTime = file.ModifiedTime,
                isMissing = file.IsMissing,
                rating = file.Rating,
                title = file.Title,
                description = file.Description,
                tags
            };

            AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        Table table = new();
        _ = table.Border(TableBorder.Rounded);
        _ = table.AddColumn("Field");
        _ = table.AddColumn("Value");

        table.AddRow("Name", Markup.Escape(file.Name) + (file.IsMissing ? " [yellow](missing)[/]" : string.Empty));
        table.AddRow("Path", Markup.Escape(file.Path));
        table.AddRow("Size", CliHelpers.HumanizeBytes(file.Size));
        table.AddRow("Hash", Markup.Escape(file.Hash ?? "not hashed"));
        table.AddRow("Added", DateTimeOffset.FromUnixTimeSeconds(file.DateAdded).ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
        table.AddRow("Modified", DateTimeOffset.FromUnixTimeSeconds(file.ModifiedTime).ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
        table.AddRow("Rating", file.Rating?.ToString(CultureInfo.InvariantCulture) ?? "none");
        table.AddRow("Title", Markup.Escape(file.Title ?? string.Empty));
        table.AddRow("Description", Markup.Escape(file.Description ?? string.Empty));
        table.AddRow("Tags", Markup.Escape(string.Join(", ", tags)));

        AnsiConsole.Write(table);
        return 0;
    }
}
