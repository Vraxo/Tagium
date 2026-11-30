using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Tags;

namespace Tagium.Cli.Commands;

public sealed class AliasAddCommand : Command<AliasAddCommand.AliasAddSettings>
{
    private readonly LibraryService _library;

    public AliasAddCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class AliasAddSettings : CommandSettings
    {
        [CommandArgument(0, "<tag>")]
        public string Tag { get; set; } = string.Empty;

        [CommandArgument(1, "<alias>")]
        public string Alias { get; set; } = string.Empty;
    }

    public override int Execute(CommandContext context, AliasAddSettings settings, CancellationToken cancellationToken)
    {
        Tag? tag = TagCliSupport.ResolveTag(_library, settings.Tag);
        if (tag is null)
        {
            TagCliSupport.ReportTagNotFound(settings.Tag);
            return 1;
        }

        string canonical = TagFormatter.CanonicalizeName(settings.Alias);
        if (canonical.Length == 0)
        {
            AnsiConsole.MarkupLine("[red]Alias must not be empty.[/]");
            return 1;
        }

        if (!_library.AddTagAlias(tag.Id, canonical))
        {
            AnsiConsole.MarkupLine($"[red]Could not add alias '{Markup.Escape(canonical)}' — it is already in use by a tag or another alias.[/]");
            return 1;
        }

        AnsiConsole.MarkupLine($"[green]Added alias[/] '{Markup.Escape(canonical)}' to tag '{Markup.Escape(tag.Name)}'");
        return 0;
    }
}
