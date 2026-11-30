using System.IO.Compression;
using Microsoft.Data.Sqlite;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core;

namespace Tagium.Cli.Commands;

/// <summary>tagium backup — snapshot the whole Tagium data directory state (library.db, cache.db, settings.json) into one zip.</summary>
public sealed class BackupCommand : AsyncCommand<BackupCommand.BackupSettings>
{
    private readonly DatabaseManager _db;

    public BackupCommand(DatabaseManager db)
    {
        _db = db;
    }

    public sealed class BackupSettings : CommandSettings
    {
        /// <summary>Destination file (or an existing directory to drop the default-named backup into). Defaults to the desktop.</summary>
        [CommandOption("-o|--output <PATH>")]
        public string? Output { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, BackupSettings settings, CancellationToken cancellationToken)
    {
        string destination = CliHelpers.ResolveOutputPath(settings.Output, $"tagium_backup_{DateTime.Now:yyyyMMdd_HHmm}.zip");
        string tempDir = Path.Combine(Path.GetTempPath(), "tagium-backup-" + Guid.NewGuid().ToString("N"));

        try
        {
            CliHelpers.EnsureParentDirectory(destination);
            Directory.CreateDirectory(tempDir);

            await Task.Run(() =>
            {
                // VACUUM INTO produces one small, consistent file per database (including anything still in the WAL).
                VacuumInto(_db.LibraryDbPath, Path.Combine(tempDir, "library.db"));
                VacuumInto(_db.CacheDbPath, Path.Combine(tempDir, "cache.db"));

                string settingsSource = Path.Combine(AppDataHelper.GetBaseDirectory(), "settings.json");
                if (File.Exists(settingsSource))
                {
                    File.Copy(settingsSource, Path.Combine(tempDir, "settings.json"));
                }

                if (File.Exists(destination))
                {
                    File.Delete(destination);
                }

                ZipFile.CreateFromDirectory(tempDir, destination);
            }, cancellationToken);

            FileInfo info = new(destination);
            AnsiConsole.MarkupLine($"[green]Backup saved to[/] {Markup.Escape(destination)} ({CliHelpers.HumanizeBytes(info.Length)})");
            return 0;
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Backup failed:[/] {Markup.Escape(ex.Message)}");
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

    private static void VacuumInto(string source, string destination)
    {
        using SqliteConnection connection = new($"Data Source={source}");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "VACUUM INTO @destination";
        command.Parameters.AddWithValue("@destination", destination);
        command.ExecuteNonQuery();
    }
}
