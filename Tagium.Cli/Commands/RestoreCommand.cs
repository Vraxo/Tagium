using System.IO.Compression;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core;

namespace Tagium.Cli.Commands;

/// <summary>tagium restore — overwrite the Tagium data files with a backup archive created by `tagium backup`.</summary>
public sealed class RestoreCommand : AsyncCommand<RestoreCommand.RestoreSettings>
{
    private readonly DatabaseManager _db;

    public RestoreCommand(DatabaseManager db)
    {
        _db = db;
    }

    public sealed class RestoreSettings : CommandSettings
    {
        /// <summary>Backup archive created by `tagium backup`.</summary>
        [CommandArgument(0, "<file>")]
        public string FilePath { get; set; } = string.Empty;

        /// <summary>Skip the confirmation prompt. Required when stdin isn't interactive.</summary>
        [CommandOption("-y|--yes")]
        public bool Yes { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, RestoreSettings settings, CancellationToken cancellationToken)
    {
        string source = Path.GetFullPath(settings.FilePath);
        if (!File.Exists(source))
        {
            AnsiConsole.MarkupLine($"[red]Backup file not found:[/] {Markup.Escape(source)}");
            return 1;
        }

        string tempDir = Path.Combine(Path.GetTempPath(), "tagium-restore-" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(tempDir);
            ZipFile.ExtractToDirectory(source, tempDir);

            string libSnapshot = Path.Combine(tempDir, "library.db");
            string cacheSnapshot = Path.Combine(tempDir, "cache.db");
            if (!File.Exists(libSnapshot) || !File.Exists(cacheSnapshot))
            {
                AnsiConsole.MarkupLine($"[red]Not a Tagium backup archive:[/] expected library.db and cache.db inside {Markup.Escape(source)}");
                return 1;
            }

            bool confirmed = settings.Yes
                || (!Console.IsInputRedirected
                    && AnsiConsole.Confirm("Overwrite the current library, cache and settings with the backup? This cannot be undone.", defaultValue: false));

            if (!confirmed)
            {
                AnsiConsole.MarkupLine("[yellow]Aborted.[/]");
                return 2;
            }

            string baseDir = AppDataHelper.GetBaseDirectory();
            await Task.Run(() =>
            {
                File.Copy(libSnapshot, _db.LibraryDbPath, true);
                File.Copy(cacheSnapshot, _db.CacheDbPath, true);

                // Drop stale WAL/SHM sidecars so SQLite doesn't replay them onto the restored files.
                foreach (string dbPath in new[] { _db.LibraryDbPath, _db.CacheDbPath })
                {
                    foreach (string suffix in new[] { "-wal", "-shm" })
                    {
                        string sidecar = dbPath + suffix;
                        if (File.Exists(sidecar))
                        {
                            File.Delete(sidecar);
                        }
                    }
                }

                string settingsSnapshot = Path.Combine(tempDir, "settings.json");
                if (File.Exists(settingsSnapshot))
                {
                    File.Copy(settingsSnapshot, Path.Combine(baseDir, "settings.json"), true);
                }
            }, cancellationToken);

            AnsiConsole.MarkupLine("[green]Library restored.[/] Restart Tagium for the change to take effect.");
            return 0;
        }
        catch (InvalidDataException)
        {
            AnsiConsole.MarkupLine($"[red]Not a valid zip archive:[/] {Markup.Escape(source)}");
            return 1;
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Restore failed:[/] {Markup.Escape(ex.Message)}");
            return 1;
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, true); }
                catch { /* best effort cleanup of a temp folder */ }
            }
        }
    }
}
