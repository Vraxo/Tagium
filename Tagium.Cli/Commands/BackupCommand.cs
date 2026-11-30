using System.IO.Compression;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core;

namespace Tagium.Cli.Commands;

public sealed class BackupCommand : AsyncCommand<BackupCommand.BackupSettings>
{
    private readonly DatabaseManager _db;

    public BackupCommand(DatabaseManager db)
    {
        _db = db;
    }

    public sealed class BackupSettings : CommandSettings
    {
        [CommandOption("-o|--output <PATH>")]
        public string? Output { get; set; }

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, BackupSettings settings, CancellationToken cancellationToken)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tagium-backup-" + Guid.NewGuid().ToString("N"));

        try
        {
            string destination = CliHelpers.ResolveOutputPath(settings.Output, $"tagium_backup_{DateTime.Now:yyyyMMdd_HHmm}.zip");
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
            if (settings.Json)
            {
                AnsiConsole.WriteLine(JsonSerializer.Serialize(new { output = destination, sizeBytes = info.Length }, new JsonSerializerOptions { WriteIndented = true }));
                return 0;
            }

            AnsiConsole.MarkupLine($"[green]Backup saved to[/] {Markup.Escape(destination)} ({CliHelpers.HumanizeBytes(info.Length)})");
            return 0;
        }
        catch (Exception ex)
        {
            if (settings.Json)
            {
                AnsiConsole.WriteLine(JsonSerializer.Serialize(new { error = ex.Message }, new JsonSerializerOptions { WriteIndented = true }));
                return 1;
            }

            AnsiConsole.MarkupLine($"[red]Backup failed:[/] {Markup.Escape(ex.Message)}");
            return 1;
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
