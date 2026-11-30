using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Maintenance;

namespace Tagium.Cli.Commands;

/// <summary>tagium integrity — probe the filesystem for missing files and reconcile the catalog.</summary>
public sealed class IntegrityCommand : AsyncCommand<IntegrityCommand.IntegritySettings>
{
    private readonly LibraryIntegrityService _integrity;

    public IntegrityCommand(LibraryIntegrityService integrity)
    {
        _integrity = integrity;
    }

    public sealed class IntegritySettings : CommandSettings
    {
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, IntegritySettings settings, CancellationToken cancellationToken)
    {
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
