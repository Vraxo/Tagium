using System.Globalization;
using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Tags;

namespace Tagium.Cli.Commands;

public sealed class TagListCommand : Command<TagListCommand.TagListSettings>
{
    private readonly LibraryService _library;

    public TagListCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class TagListSettings : CommandSettings
    {
        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, TagListSettings settings, CancellationToken cancellationToken)
    {
        List<Tag> tags = _library.GetTags();
        Dictionary<Guid, List<string>> aliases = _library.GetAliasesByTagIds(tags.Select(t => t.Id));

        if (settings.Json)
        {
            var payload = tags.Select(tag => new
            {
                id = tag.Id,
                name = tag.Name,
                colorHex = tag.ColorHex,
                emoji = tag.Emoji,
                fileCount = tag.FileCount,
                category = tag.Category,
                aliases = aliases.GetValueOrDefault(tag.Id) ?? new List<string>()
            });

            AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        Table table = new();
        _ = table.Border(TableBorder.Rounded);
        _ = table.AddColumn("Name");
        _ = table.AddColumn(new TableColumn("Files").RightAligned());
        _ = table.AddColumn("Aliases");

        foreach (Tag tag in tags)
        {
            string swatch = $"[{TagCliSupport.SafeColor(tag.ColorHex)}]●[/]";
            string name = Markup.Escape(tag.Name);
            string aliasText = Markup.Escape(string.Join(", ", aliases.GetValueOrDefault(tag.Id) ?? []));
            table.AddRow($"{swatch} {name}", tag.FileCount.ToString(CultureInfo.InvariantCulture), aliasText);
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[dim]{tags.Count} tag(s)[/]");
        return 0;
    }
}
