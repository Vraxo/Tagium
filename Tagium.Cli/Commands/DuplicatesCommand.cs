using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Files;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class DuplicatesCommand : Command<DuplicatesCommand.DuplicatesSettings>
{
    private readonly LibraryService _library;

    public DuplicatesCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class DuplicatesSettings : CommandSettings
    {
        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, DuplicatesSettings settings, CancellationToken cancellationToken)
    {
        List<List<FileEntry>> groups = _library.GetDuplicateGroups();

        if (settings.Json)
        {
            var payload = groups.Select(group => new
            {
                hash = group[0].Hash,
                size = group[0].Size,
                count = group.Count,
                files = group.Select(file => file.Path).ToList()
            });

            AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        if (groups.Count == 0)
        {
            AnsiConsole.MarkupLine("[green]No duplicates found.[/]");
            return 0;
        }

        int total = 0;
        foreach (List<FileEntry> group in groups)
        {
            total += group.Count;
            string hash = group[0].Hash ?? string.Empty;
            string hashPrefix = hash.Length <= 12 ? hash : hash[..12] + "…";
            AnsiConsole.MarkupLine($"[bold]{group.Count} copies[/] — {CliHelpers.HumanizeBytes(group[0].Size)} each — hash [dim]{Markup.Escape(hashPrefix)}[/]");
            foreach (FileEntry file in group)
            {
                AnsiConsole.MarkupLine($"  {Markup.Escape(file.Path)}");
            }
        }

        AnsiConsole.MarkupLine($"[dim]{groups.Count} duplicate group(s), {total} file(s) total[/]");
        return 0;
    }
}
