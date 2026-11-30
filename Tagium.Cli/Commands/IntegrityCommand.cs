using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Maintenance;

namespace Tagium.Cli.Commands;

public sealed class IntegrityCommand : AsyncCommand<IntegrityCommand.IntegritySettings>
{
    private readonly LibraryIntegrityService _integrity;

    public IntegrityCommand(LibraryIntegrityService integrity)
    {
        _integrity = integrity;
    }

    public sealed class IntegritySettings : CommandSettings
    {
        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, IntegritySettings settings, CancellationToken cancellationToken)
    {
        if (settings.Json)
        {
            IntegrityScanResult scan = await _integrity.ScanAsync();
            var payload = new { filesScanned = scan.FilesScanned, newlyMissing = scan.NewlyMissing, newlyFound = scan.NewlyFound };
            AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        IntegrityScanResult result = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync<IntegrityScanResult>("Checking the filesystem for missing files…", _ => _integrity.ScanAsync());

        Table table = new Table().Border(TableBorder.Rounded);
        table.AddColumn("Files scanned");
        table.AddColumn("Newly missing");
        table.AddColumn("Newly found");
        table.AddRow(
            result.FilesScanned.ToString(),
            result.NewlyMissing.ToString(),
            result.NewlyFound.ToString());

        AnsiConsole.Write(table);
        return 0;
    }
}
