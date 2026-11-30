using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Maintenance;

namespace Tagium.Cli.Commands;

public sealed class PurgeMissingCommand : AsyncCommand<PurgeMissingCommand.PurgeMissingSettings>
{
    private readonly LibraryIntegrityService _integrity;
    private readonly LibraryService _library;

    public PurgeMissingCommand(LibraryIntegrityService integrity, LibraryService library)
    {
        _integrity = integrity;
        _library = library;
    }

    public sealed class PurgeMissingSettings : CommandSettings
    {
        [CommandOption("-y|--yes")]
        public bool Yes { get; set; }

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, PurgeMissingSettings settings, CancellationToken cancellationToken)
    {
        if (settings.Json)
        {
            IntegrityScanResult scan = await _integrity.ScanAsync();
            int missing = _library.GetMissingFileCount();
            if (missing == 0)
            {
                WriteJson(new { purged = 0, newlyMissing = scan.NewlyMissing });
                return 0;
            }

            bool confirmed = settings.Yes
                || (!CliHelpers.IsNonInteractive
                    && AnsiConsole.Confirm($"Remove {missing} missing file(s) from the catalog? Files on disk are not touched.", defaultValue: false));

            if (!confirmed)
            {
                WriteJson(new { purged = 0, cancelled = true, newlyMissing = scan.NewlyMissing });
                return 2;
            }

            await _integrity.PurgeMissingAsync();
            WriteJson(new { purged = missing, newlyMissing = scan.NewlyMissing });
            return 0;
        }

        IntegrityScanResult scanText = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync<IntegrityScanResult>("Checking the filesystem for missing files…", _ => _integrity.ScanAsync());

        int missingText = _library.GetMissingFileCount();
        if (missingText == 0)
        {
            AnsiConsole.MarkupLine("[green]No missing files in the catalog. Nothing to purge.[/]");
            return 0;
        }

        bool confirmedText = settings.Yes
            || (!CliHelpers.IsNonInteractive
                && AnsiConsole.Confirm($"Remove {missingText} missing file(s) from the catalog? Files on disk are not touched.", defaultValue: false));

        if (!confirmedText)
        {
            AnsiConsole.MarkupLine("[yellow]Aborted.[/]");
            return 2;
        }

        await _integrity.PurgeMissingAsync();
        AnsiConsole.MarkupLine($"[green]Purged {missingText} missing file(s) from the catalog.[/] (newly marked missing this run: {scanText.NewlyMissing})");
        return 0;
    }

    private static void WriteJson(object payload) =>
        AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
}
