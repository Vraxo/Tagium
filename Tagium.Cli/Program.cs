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
                cfg.SetHelpProvider(new TagiumHelpProvider(cfg.Settings));
                cfg.AddExample("roots", "add", "D:\\photos\\landscapes");
                cfg.AddExample("tag", "create", "mountains", "--color", "\"#3B6EA5\"");
                cfg.AddExample("tag", "edit", "mountains", "--color", "\"#8BC34A\"");
                cfg.AddExample("tag", "assign", "mountains", "D:\\photos\\landscapes\\sunrise.jpg");
                cfg.AddExample("search", "tag:mountains");
                cfg.AddExample("file", "D:\\photos\\landscapes\\sunrise.jpg", "--json");

                cfg.AddCommand<ExportCommand>("export")
                    .WithDescription("Export the catalog as JSON or CSV [[--output <path>]]");
                cfg.AddCommand<ScanCommand>("scan")
                    .WithDescription("Rescan every library root for new, changed or missing files. [[--json]]");
                cfg.AddCommand<IntegrityCommand>("integrity")
                    .WithDescription("Probe the filesystem and reconcile missing-file flags in the catalog. [[--json]]");
                cfg.AddCommand<PurgeMissingCommand>("purge-missing")
                    .WithDescription("Remove catalog entries whose files no longer exist (asks first; use --yes in scripts). [[--json]]");
                cfg.AddCommand<ThumbnailsCommand>("thumbnails")
                    .WithDescription("Pre-generate thumbnails for every file that has none. [[--json]]");
                cfg.AddCommand<BackupCommand>("backup")
                    .WithDescription("Back up the library database to a file (defaults to the desktop). [[--json]]");
                cfg.AddCommand<RestoreCommand>("restore")
                    .WithDescription("Restore the library database from a backup file (asks first; use --yes in scripts). [[--json]]");
                cfg.AddCommand<StatsCommand>("stats")
                    .WithDescription("Print whole-library counters (file counts, size, duplicates, tags, roots). [[--json]]");
                cfg.AddCommand<SearchCommand>("search")
                    .WithDescription("Search the DSL (tag:wallpaper, rating:>=4); --folder lists a folder [[--json]]");
                cfg.AddCommand<FileCommand>("file")
                    .WithDescription("Show one file's catalog entry: tagium file <path> [[--json]]");
                cfg.AddBranch("tag", tag =>
                {
                    tag.AddCommand<TagListCommand>("list")
                        .WithDescription("List tags with file counts and aliases. [[--json]]");
                    tag.AddCommand<TagCreateCommand>("create")
                        .WithDescription("Create a tag: tagium tag create <name> [[--color <hex>]] [[--emoji <emoji>]] [[--json]]");
                    tag.AddCommand<TagEditCommand>("edit")
                        .WithDescription("Edit a tag's color or emoji: tagium tag edit <tag> [[--color <hex>]] [[--emoji <emoji>]] [[--clear-emoji]] [[--json]]");
                    tag.AddCommand<TagRenameCommand>("rename")
                        .WithDescription("Rename a tag: tagium tag rename <tag> <new-name> [[--json]] (rewrites embedded keywords)");
                    tag.AddCommand<TagDeleteCommand>("delete")
                        .WithDescription("Delete a tag and its assignments: tagium tag delete <tag> [[--yes]] [[--json]] (asks first)");
                    tag.AddCommand<TagAssignCommand>("assign")
                        .WithDescription("Tag files: tagium tag assign <tag> <file> [[<file>...]] [[--json]]");
                    tag.AddCommand<TagUnassignCommand>("unassign")
                        .WithDescription("Remove a tag from files: tagium tag unassign <tag> <file> [[<file>...]] [[--json]]");
                });
                cfg.AddBranch("alias", alias =>
                {
                    alias.AddCommand<AliasAddCommand>("add")
                        .WithDescription("Alias a tag: tagium alias add <tag> <alias> [[--json]]");
                    alias.AddCommand<AliasRemoveCommand>("remove")
                        .WithDescription("Remove an alias: tagium alias remove <tag> <alias> [[--json]]");
                    alias.AddCommand<AliasListCommand>("list")
                        .WithDescription("List a tag's aliases: tagium alias list <tag> [[--json]]");
                });
                cfg.AddBranch("roots", roots =>
                {
                    roots.AddCommand<RootsListCommand>("list")
                        .WithDescription("List library roots with enabled state and last scan time. [[--json]]");
                    roots.AddCommand<RootsAddCommand>("add")
                        .WithDescription("Register a library folder: tagium roots add <path> [[--json]]");
                    roots.AddCommand<RootsRemoveCommand>("remove")
                        .WithDescription("Unregister a root and drop its cataloged entries: tagium roots remove <root> [[--yes]] [[--json]]");
                    roots.AddCommand<RootsEnableCommand>("enable")
                        .WithDescription("Enable a library root: tagium roots enable <root> [[--json]]");
                    roots.AddCommand<RootsDisableCommand>("disable")
                        .WithDescription("Disable a library root: tagium roots disable <root> [[--json]]");
                });
                cfg.AddCommand<RateCommand>("rate")
                    .WithDescription("Set or clear file ratings (rewrites embedded keywords) [[--json]]");
                cfg.AddCommand<DuplicatesCommand>("duplicates")
                    .WithDescription("List duplicate file groups by content hash. [[--json]]");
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
