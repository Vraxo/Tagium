using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Maintenance;

namespace Tagium.Cli.Commands;

/// <summary>tagium purge-missing — drop entries whose files no longer exist from the catalog.</summary>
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
        /// <summary>Skip the confirmation prompt. Required when stdin isn't interactive.</summary>
        [CommandOption("-y|--yes")]
        public bool Yes { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, PurgeMissingSettings settings, CancellationToken cancellationToken)
    {
        IntegrityScanResult scan = await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .StartAsync<IntegrityScanResult>("Checking the filesystem for missing files…", _ => _integrity.ScanAsync());

        int missing = _library.GetMissingFileCount();
        if (missing == 0)
        {
            AnsiConsole.MarkupLine("[green]No missing files in the catalog. Nothing to purge.[/]");
            return 0;
        }

        bool confirmed = settings.Yes
            || (!Console.IsInputRedirected
                && AnsiConsole.Confirm($"Remove {missing} missing file(s) from the catalog? Files on disk are not touched.", defaultValue: false));

        if (!confirmed)
        {
            AnsiConsole.MarkupLine("[yellow]Aborted.[/]");
            return 2;
        }

        await _integrity.PurgeMissingAsync();
        AnsiConsole.MarkupLine($"[green]Purged {missing} missing file(s) from the catalog.[/] (newly marked missing this run: {scan.NewlyMissing})");
        return 0;
    }
}
