using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core;
using Tagium.Cli.Commands;

namespace Tagium.Cli;

public static class Program
{
    public static int Main(string[] args)
    {
        // Keep CLI diagnostics out of the UI log the desktop app writes.
        string baseDirectory = AppDataHelper.GetBaseDirectory();
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Warning()
            .WriteTo.File(Path.Combine(baseDirectory, "tagium-cli.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7)
            .CreateLogger();

        ServiceCollection services = new();
        _ = services.AddLogging(loggingBuilder => loggingBuilder.AddSerilog(dispose: true));
        _ = services.AddTagiumCore();

        TypeRegistrar registrar = new(services);
        try
        {
            CommandApp app = new(registrar);
            app.Configure(cfg =>
            {
                cfg.SetApplicationName("tagium");

                cfg.AddCommand<ExportCommand>("export")
                    .WithDescription("Export the catalog as JSON or CSV: tagium export <json|csv> [[--output <path>]]");
                cfg.AddCommand<ScanCommand>("scan")
                    .WithDescription("Rescan every library root for new, changed or missing files.");
                cfg.AddCommand<IntegrityCommand>("integrity")
                    .WithDescription("Probe the filesystem and reconcile missing-file flags in the catalog.");
                cfg.AddCommand<PurgeMissingCommand>("purge-missing")
                    .WithDescription("Remove catalog entries whose files no longer exist (asks first; use --yes in scripts).");
                cfg.AddCommand<ThumbnailsCommand>("thumbnails")
                    .WithDescription("Pre-generate thumbnails for every file that has none.");
                cfg.AddCommand<BackupCommand>("backup")
                    .WithDescription("Back up the library database to a file (defaults to the desktop).");
                cfg.AddCommand<RestoreCommand>("restore")
                    .WithDescription("Restore the library database from a backup file (asks first; use --yes in scripts).");
                cfg.AddCommand<StatsCommand>("stats")
                    .WithDescription("Print whole-library counters (file counts, size, duplicates, tags, roots).");
                cfg.AddCommand<SearchCommand>("search")
                    .WithDescription("Run the library search DSL, e.g. tagium search \"tag:wallpaper rating:>=4\".");
            });

            return app.Run(args);
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Fatal error:[/] {Markup.Escape(ex.Message)}");
            return 1;
        }
        finally
        {
            // Dispose the provider so the ExifTool daemon and Serilog shut down cleanly.
            registrar.Provider?.Dispose();
            Log.CloseAndFlush();
        }
    }
}
