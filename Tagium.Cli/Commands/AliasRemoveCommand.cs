using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Tags;

namespace Tagium.Cli.Commands;

public sealed class AliasRemoveCommand : Command<AliasRemoveCommand.AliasRemoveSettings>
{
    private readonly LibraryService _library;

    public AliasRemoveCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class AliasRemoveSettings : CommandSettings
    {
        [CommandArgument(0, "<tag>")]
        public string Tag { get; set; } = string.Empty;

        [CommandArgument(1, "<alias>")]
        public string Alias { get; set; } = string.Empty;
    }

    public override int Execute(CommandContext context, AliasRemoveSettings settings, CancellationToken cancellationToken)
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

        if (!_library.GetAliases(tag.Id).Contains(canonical))
        {
            AnsiConsole.MarkupLine($"[yellow]Tag '{Markup.Escape(tag.Name)}' has no alias '{Markup.Escape(canonical)}'.[/]");
            return 1;
        }

        _library.RemoveTagAlias(tag.Id, canonical);
        AnsiConsole.MarkupLine($"[green]Removed alias[/] '{Markup.Escape(canonical)}' from tag '{Markup.Escape(tag.Name)}'");
        return 0;
    }
}
