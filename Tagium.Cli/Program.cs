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
        string baseDirectory = AppDataHelper.GetBaseDirectory();
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Warning()
            // Serilog inserts the day between the name and the extension: tagium-cli-20261205.log
            .WriteTo.File(Path.Combine(baseDirectory, "logs", "tagium-cli-.log"),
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
                cfg.SetHelpProvider(new TagiumHelpProvider(cfg.Settings));
                cfg.AddExample("root", "add", "D:\\photos\\landscapes");
                cfg.AddExample("tag", "create", "mountains", "--color", "\"#3B6EA5\"");
                cfg.AddExample("tag", "edit", "mountains", "--color", "\"#8BC34A\"");
                cfg.AddExample("tag", "assign", "mountains", "D:\\photos\\landscapes\\sunrise.jpg");
                cfg.AddExample("search", "tag:mountains");
                cfg.AddExample("file", "D:\\photos\\landscapes\\sunrise.jpg", "--json");
                cfg.AddExample("search", "tag:mountains", "--json");

                cfg.AddCommand<ExportCommand>("export")
                    .WithDescription("Export the catalog as JSON or CSV.");
                cfg.AddCommand<ScanCommand>("scan")
                    .WithDescription("Rescan every library root for new, changed or missing files.");
                cfg.AddCommand<IntegrityCommand>("integrity")
                    .WithDescription("Reconcile missing-file flags with the filesystem.");
                cfg.AddCommand<PurgeMissingCommand>("purge-missing")
                    .WithDescription("Remove catalog entries whose files no longer exist (asks first; use --yes in scripts).");
                cfg.AddCommand<ThumbnailsCommand>("thumbnails")
                    .WithDescription("Pre-generate thumbnails for files that have none.");
                cfg.AddCommand<BackupCommand>("backup")
                    .WithDescription("Back up the library database to a file (defaults to the desktop).");
                cfg.AddCommand<RestoreCommand>("restore")
                    .WithDescription("Restore the library database from a backup file (asks first; use --yes in scripts).");
                cfg.AddCommand<StatsCommand>("stats")
                    .WithDescription("Print whole-library counters.");
                cfg.AddCommand<SearchCommand>("search")
                    .WithDescription("Search the DSL; --folder lists a folder.");
                cfg.AddCommand<FileCommand>("file")
                    .WithDescription("Show one file's catalog entry.");
                cfg.AddBranch("tag", tag =>
                {
                    tag.AddCommand<TagListCommand>("list")
                        .WithDescription("List tags with file counts and aliases.");
                    tag.AddCommand<TagCreateCommand>("create")
                        .WithDescription("Create a tag.");
                    tag.AddCommand<TagEditCommand>("edit")
                        .WithDescription("Edit a tag's color or emoji.");
                    tag.AddCommand<TagRenameCommand>("rename")
                        .WithDescription("Rename a tag (rewrites embedded keywords).");
                    tag.AddCommand<TagDeleteCommand>("delete")
                        .WithDescription("Delete a tag and its assignments (asks first; use --yes in scripts).");
                    tag.AddCommand<TagAssignCommand>("assign")
                        .WithDescription("Tag files (rewrites embedded keywords).");
                    tag.AddCommand<TagUnassignCommand>("unassign")
                        .WithDescription("Remove a tag from files.");
                    tag.AddBranch("alias", alias =>
                    {
                        alias.AddCommand<AliasAddCommand>("add")
                            .WithDescription("Alias a tag.");
                        alias.AddCommand<AliasRemoveCommand>("remove")
                            .WithDescription("Remove an alias from a tag.");
                        alias.AddCommand<AliasListCommand>("list")
                            .WithDescription("List a tag's aliases.");
                    });
                });
                // Legacy top-level spelling, kept so existing scripts keep working.
                // TagiumHelpProvider hides it from root help.
                cfg.AddBranch("alias", alias =>
                {
                    alias.AddCommand<AliasAddCommand>("add")
                        .WithDescription("Alias a tag.");
                    alias.AddCommand<AliasRemoveCommand>("remove")
                        .WithDescription("Remove an alias from a tag.");
                    alias.AddCommand<AliasListCommand>("list")
                        .WithDescription("List a tag's aliases.");
                });
                cfg.AddBranch("root", root =>
                {
                    root.AddCommand<RootListCommand>("list")
                        .WithDescription("List library roots with enabled state and last scan time.");
                    root.AddCommand<RootAddCommand>("add")
                        .WithDescription("Register a library folder.");
                    root.AddCommand<RootRemoveCommand>("remove")
                        .WithDescription("Unregister a root and drop its cataloged entries (asks first; use --yes in scripts).");
                    root.AddCommand<RootEnableCommand>("enable")
                        .WithDescription("Enable a library root.");
                    root.AddCommand<RootDisableCommand>("disable")
                        .WithDescription("Disable a library root.");
                });
                cfg.AddCommand<RateCommand>("rate")
                    .WithDescription("Set or clear file ratings (rewrites embedded keywords).");
                cfg.AddCommand<DuplicatesCommand>("duplicates")
                    .WithDescription("List duplicate file groups by content hash.");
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
