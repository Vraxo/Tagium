using System.Text.RegularExpressions;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Tags;

namespace Tagium.Cli.Commands;

public sealed class TagCreateCommand : Command<TagCreateCommand.TagCreateSettings>
{
    private readonly LibraryService _library;

    public TagCreateCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class TagCreateSettings : CommandSettings
    {
        [CommandArgument(0, "<name>")]
        public string Name { get; set; } = string.Empty;

        [CommandOption("--color <hex>")]
        public string? Color { get; set; }

        [CommandOption("--emoji <emoji>")]
        public string? Emoji { get; set; }

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, TagCreateSettings settings, CancellationToken cancellationToken)
    {
        string canonical = TagFormatter.CanonicalizeName(settings.Name);
        if (canonical.Length == 0)
        {
            return Fail(settings.Json, "Tag name must not be empty.");
        }

        if (_library.ResolveTagId(canonical) is not null)
        {
            return ReportNameConflict(settings.Json, _library, canonical);
        }

        string color = "#757575";
        if (settings.Color is not null)
        {
            string input = settings.Color.Trim();
            if (!Regex.IsMatch(input, "^#[0-9a-fA-F]{6}$"))
            {
                return Fail(settings.Json, $"--color must look like #757575, got '{input}'.");
            }

            color = input.ToLowerInvariant();
        }

        string? emoji = null;
        if (!string.IsNullOrWhiteSpace(settings.Emoji))
        {
            emoji = settings.Emoji.Trim();
            if (emoji.Length > 4)
            {
                return Fail(settings.Json, "--emoji must be at most 4 characters.");
            }
        }

        _library.AddTag(canonical, color, emoji);
        Guid? id = _library.ResolveTagId(canonical);
        if (settings.Json)
        {
            CliHelpers.WriteJson(new { created = true, name = canonical, id, color, emoji });
            return 0;
        }

        AnsiConsole.MarkupLine($"[green]Created tag[/] '{Markup.Escape(canonical)}' [{TagCliSupport.SafeColor(color)}]●[/]");
        return 0;
    }

    private static int Fail(bool json, string message)
    {
        if (json)
        {
            CliHelpers.WriteJson(new { error = message });
            return 1;
        }

        AnsiConsole.MarkupLine($"[red]{Markup.Escape(message)}[/]");
        return 1;
    }

    private static int ReportNameConflict(bool json, LibraryService library, string canonical)
    {
        NameConflict? conflict = TagCliSupport.ResolveNameConflict(library, canonical);
        string message = conflict is null
            ? $"A tag or alias named '{canonical}' already exists."
            : conflict.Kind == "tag"
                ? $"A tag named '{canonical}' already exists ({conflict.FileCount} file(s))."
                : $"'{canonical}' is already an alias of tag '{conflict.TagName}'.";

        if (json)
        {
            CliHelpers.WriteJson(conflict is null
                ? new
                {
                    error = message,
                    existing = (object?)null
                }
                : new
                {
                    error = message,
                    existing = (object?)new { kind = conflict.Kind, id = conflict.TagId, name = conflict.TagName, fileCount = conflict.FileCount }
                });
            return 1;
        }

        AnsiConsole.MarkupLine($"[red]{Markup.Escape(message)}[/]");
        return 1;
    }
}
