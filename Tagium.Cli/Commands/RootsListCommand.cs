using System.Globalization;
using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class RootsListCommand : Command<RootsListCommand.RootsListSettings>
{
    private readonly LibraryService _library;

    public RootsListCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class RootsListSettings : CommandSettings
    {
        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, RootsListSettings settings, CancellationToken cancellationToken)
    {
        List<LibraryRoot> roots = _library.GetRoots();

        if (settings.Json)
        {
            var payload = roots.Select(root => new
            {
                id = root.Id,
                path = root.Path,
                isEnabled = root.IsEnabled,
                lastScanTime = root.LastScanTime
            });

            AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        if (roots.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No library roots registered.[/] Add one with: tagium roots add <path>");
            return 0;
        }

        Table table = new();
        _ = table.Border(TableBorder.Rounded);
        _ = table.AddColumn("Path");
        _ = table.AddColumn("Enabled");
        _ = table.AddColumn("Last Scan");

        foreach (LibraryRoot root in roots)
        {
            string lastScan = root.LastScanTime is long seconds
                ? DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
                : "never";
            table.AddRow(Markup.Escape(root.Path), root.IsEnabled ? "yes" : "no", lastScan);
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[dim]{roots.Count} root(s)[/]");
        return 0;
    }
}
