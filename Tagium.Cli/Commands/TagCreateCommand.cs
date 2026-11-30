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
    }

    public override int Execute(CommandContext context, TagCreateSettings settings, CancellationToken cancellationToken)
    {
        string canonical = TagFormatter.CanonicalizeName(settings.Name);
        if (canonical.Length == 0)
        {
            AnsiConsole.MarkupLine("[red]Tag name must not be empty.[/]");
            return 1;
        }

        if (_library.ResolveTagId(canonical) is not null)
        {
            AnsiConsole.MarkupLine($"[red]A tag or alias named '{Markup.Escape(canonical)}' already exists.[/]");
            return 1;
        }

        string color = "#757575";
        if (settings.Color is not null)
        {
            string input = settings.Color.Trim();
            if (!Regex.IsMatch(input, "^#[0-9a-fA-F]{6}$"))
            {
                AnsiConsole.MarkupLine($"[red]--color must look like #757575, got '{Markup.Escape(input)}'.[/]");
                return 1;
            }

            color = input.ToLowerInvariant();
        }

        string? emoji = null;
        if (!string.IsNullOrWhiteSpace(settings.Emoji))
        {
            emoji = settings.Emoji.Trim();
            if (emoji.Length > 4)
            {
                AnsiConsole.MarkupLine("[red]--emoji must be at most 4 characters.[/]");
                return 1;
            }
        }

        _library.AddTag(canonical, color, emoji);
        AnsiConsole.MarkupLine($"[green]Created tag[/] '{Markup.Escape(canonical)}' [{TagCliSupport.SafeColor(color)}]●[/]");
        return 0;
    }
}
