using System.IO.Compression;
using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core;

namespace Tagium.Cli.Commands;

public sealed class RestoreCommand : AsyncCommand<RestoreCommand.RestoreSettings>
{
    private readonly DatabaseManager _db;

    public RestoreCommand(DatabaseManager db)
    {
        _db = db;
    }

    public sealed class RestoreSettings : CommandSettings
    {
        [CommandArgument(0, "<file>")]
        public string FilePath { get; set; } = string.Empty;

        [CommandOption("-y|--yes")]
        public bool Yes { get; set; }

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, RestoreSettings settings, CancellationToken cancellationToken)
    {
        string source;
        try
        {
            source = Path.GetFullPath(settings.FilePath);
        }
        catch (Exception)
        {
            return Fail(settings.Json, $"Invalid backup path '{settings.FilePath}'.");
        }

        if (!File.Exists(source))
        {
            return Fail(settings.Json, $"Backup file not found: {source}");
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
                return Fail(settings.Json, $"Not a Tagium backup archive: expected library.db and cache.db inside {source}");
            }

            bool confirmed = settings.Yes
                || (!CliHelpers.IsNonInteractive
                    && AnsiConsole.Confirm("Overwrite the current library, cache and settings with the backup? This cannot be undone.", defaultValue: false));

            if (!confirmed)
            {
                if (settings.Json)
                {
                    WriteJson(new { cancelled = true });
                    return 2;
                }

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

            if (settings.Json)
            {
                WriteJson(new { restoredFrom = source });
                return 0;
            }

            AnsiConsole.MarkupLine("[green]Library restored.[/] Restart Tagium for the change to take effect.");
            return 0;
        }
        catch (InvalidDataException)
        {
            return Fail(settings.Json, $"Not a valid zip archive: {source}");
        }
        catch (Exception ex)
        {
            return Fail(settings.Json, $"Restore failed: {ex.Message}");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, true); }
                catch { }
            }
        }
    }

    private static int Fail(bool json, string message)
    {
        if (json)
        {
            WriteJson(new { error = message });
            return 1;
        }

        AnsiConsole.MarkupLine($"[red]{Markup.Escape(message)}[/]");
        return 1;
    }

    private static void WriteJson(object payload) =>
        AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
}
