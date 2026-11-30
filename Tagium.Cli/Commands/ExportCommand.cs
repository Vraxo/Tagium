using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Maintenance;

namespace Tagium.Cli.Commands;

/// <summary>tagium export json|csv — write the catalog to a flat file.</summary>
public sealed class ExportCommand : AsyncCommand<ExportCommand.ExportSettings>
{
    private readonly DataExportService _exportService;

    public ExportCommand(DataExportService exportService)
    {
        _exportService = exportService;
    }

    public sealed class ExportSettings : CommandSettings
    {
        /// <summary>"json" or "csv".</summary>
        [CommandArgument(0, "<format>")]
        public string Format { get; set; } = string.Empty;

        /// <summary>Destination file (or an existing directory to drop the default-named file into). Defaults to the desktop.</summary>
        [CommandOption("-o|--output <PATH>")]
        public string? Output { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, ExportSettings settings, CancellationToken cancellationToken)
    {
        bool isJson = string.Equals(settings.Format.Trim(), "json", StringComparison.OrdinalIgnoreCase);
        bool isCsv = string.Equals(settings.Format.Trim(), "csv", StringComparison.OrdinalIgnoreCase);
        if (!isJson && !isCsv)
        {
            AnsiConsole.MarkupLine($"[red]Unknown format '{Markup.Escape(settings.Format)}'.[/] Expected one of: json, csv.");
            return 1;
        }

        string destination = CliHelpers.ResolveOutputPath(settings.Output, isJson ? "tagium_export.json" : "tagium_export.csv");

        try
        {
            CliHelpers.EnsureParentDirectory(destination);

            // Export builds the full catalog and a tag lookup per file, so keep it off the calling thread.
            await Task.Run(async () =>
            {
                if (isJson)
                {
                    await _exportService.ExportJsonAsync(destination);
                }
                else
                {
                    await _exportService.ExportCsvAsync(destination);
                }
            });

            AnsiConsole.MarkupLine($"[green]Exported to[/] {Markup.Escape(destination)}");
            return 0;
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Export failed:[/] {Markup.Escape(ex.Message)}");
            return 1;
        }
    }
}
