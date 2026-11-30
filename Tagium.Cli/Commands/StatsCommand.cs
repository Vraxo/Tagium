using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Maintenance;

namespace Tagium.Cli.Commands;

/// <summary>tagium stats — print whole-library counters (add --json for machine-readable output).</summary>
public sealed class StatsCommand : AsyncCommand<StatsCommand.StatsSettings>
{
    private readonly LibraryService _library;

    public StatsCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class StatsSettings : CommandSettings
    {
        /// <summary>Emit the statistics as JSON instead of a table.</summary>
        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext context, StatsSettings settings, CancellationToken cancellationToken)
    {
        LibraryStats stats = await Task.Run(_library.GetStats);

        if (settings.Json)
        {
            var payload = new
            {
                dataDirectory = AppDataHelper.GetBaseDirectory(),
                totalFiles = stats.Files.TotalFiles,
                presentFiles = stats.Files.PresentFiles,
                missingFiles = stats.Files.MissingFiles,
                totalSizeBytes = stats.Files.TotalSizeBytes,
                hashedFiles = stats.Files.HashedFiles,
                duplicateGroups = stats.Files.DuplicateGroups,
                duplicateFiles = stats.Files.DuplicateFiles,
                tagCount = stats.TagCount,
                rootCount = stats.RootCount,
                extensions = stats.Extensions.Select(e => new
                {
                    extension = e.Extension,
                    fileCount = e.FileCount,
                    sizeBytes = e.SizeBytes
                })
            };

            AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        AnsiConsole.MarkupLine($"[grey]Data directory: {Markup.Escape(AppDataHelper.GetBaseDirectory())}[/]");

        Table summary = new Table().Border(TableBorder.Rounded);
        summary.AddColumn("Metric");
        summary.AddColumn(new TableColumn("Value").RightAligned());
        summary.AddRow("Total files", stats.Files.TotalFiles.ToString("N0"));
        summary.AddRow("Present files", stats.Files.PresentFiles.ToString("N0"));
        summary.AddRow("Missing files", stats.Files.MissingFiles.ToString("N0"));
        summary.AddRow("Total size", CliHelpers.HumanizeBytes(stats.Files.TotalSizeBytes));
        summary.AddRow("Hashed files", stats.Files.HashedFiles.ToString("N0"));
        summary.AddRow("Duplicate groups", stats.Files.DuplicateGroups.ToString("N0"));
        summary.AddRow("Duplicate files", stats.Files.DuplicateFiles.ToString("N0"));
        summary.AddRow("Tags", stats.TagCount.ToString("N0"));
        summary.AddRow("Library roots", stats.RootCount.ToString("N0"));
        AnsiConsole.Write(summary);

        if (stats.Extensions.Count > 0)
        {
            Table breakdown = new Table().Border(TableBorder.Rounded)
            {
                Title = new TableTitle("Extensions")
            };
            breakdown.AddColumn("Extension");
            breakdown.AddColumn(new TableColumn("Files").RightAligned());
            breakdown.AddColumn(new TableColumn("Size").RightAligned());
            foreach (ExtensionStat ext in stats.Extensions.OrderByDescending(e => e.FileCount).Take(10))
            {
                breakdown.AddRow(
                    Markup.Escape(ext.Extension),
                    ext.FileCount.ToString("N0"),
                    CliHelpers.HumanizeBytes(ext.SizeBytes));
            }

            AnsiConsole.Write(breakdown);
        }

        return 0;
    }
}
