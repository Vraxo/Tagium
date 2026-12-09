using System.Text.RegularExpressions;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Tags;

namespace Tagium.Cli.Commands;

public sealed class TagEditCommand : Command<TagEditCommand.TagEditSettings>
{
    private readonly LibraryService _library;

    public TagEditCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class TagEditSettings : CommandSettings
    {
        [CommandArgument(0, "<tag>")]
        public string Tag { get; set; } = string.Empty;

        [CommandOption("--color <hex>")]
        public string? Color { get; set; }

        [CommandOption("--emoji <emoji>")]
        public string? Emoji { get; set; }

        [CommandOption("--clear-emoji")]
        public bool ClearEmoji { get; set; }

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, TagEditSettings settings, CancellationToken cancellationToken)
    {
        Tag? resolved = TagCliSupport.ResolveTag(_library, settings.Tag);
        if (resolved is null)
        {
            TagCliSupport.ReportTagNotFound(settings.Tag, settings.Json);
            return 1;
        }

        string? color = null;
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

        if (emoji is not null && settings.ClearEmoji)
        {
            return Fail(settings.Json, "Use either --emoji or --clear-emoji, not both.");
        }

        if (color is null && emoji is null && !settings.ClearEmoji)
        {
            return Fail(settings.Json, "Nothing to change. Provide --color <hex>, --emoji <emoji> or --clear-emoji.");
        }

        if (color is not null)
        {
            resolved.ColorHex = color;
        }

        if (settings.ClearEmoji)
        {
            resolved.Emoji = null;
        }
        else if (emoji is not null)
        {
            resolved.Emoji = emoji;
        }

        _library.UpdateTag(resolved);

        if (settings.Json)
        {
            CliHelpers.WriteJson(new { edited = true, id = resolved.Id, name = resolved.Name, color = resolved.ColorHex, emoji = resolved.Emoji });
            return 0;
        }

        AnsiConsole.MarkupLine($"[green]Updated tag[/] '{Markup.Escape(resolved.Name)}' (color {TagCliSupport.SafeColor(resolved.ColorHex)} ●, emoji {Markup.Escape(resolved.Emoji ?? "none")})");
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
}
