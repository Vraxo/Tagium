using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Tags;

namespace Tagium.Cli.Commands;

public sealed class AliasListCommand : Command<AliasListCommand.AliasListSettings>
{
    private readonly LibraryService _library;

    public AliasListCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class AliasListSettings : CommandSettings
    {
        [CommandArgument(0, "<tag>")]
        public string Tag { get; set; } = string.Empty;

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, AliasListSettings settings, CancellationToken cancellationToken)
    {
        Tag? tag = TagCliSupport.ResolveTag(_library, settings.Tag);
        if (tag is null)
        {
            TagCliSupport.ReportTagNotFound(settings.Tag);
            return 1;
        }

        List<string> aliases = _library.GetAliases(tag.Id);
        if (settings.Json)
        {
            AnsiConsole.WriteLine(JsonSerializer.Serialize(aliases, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        if (aliases.Count == 0)
        {
            AnsiConsole.MarkupLine($"[dim]No aliases on tag '{Markup.Escape(tag.Name)}'.[/]");
            return 0;
        }

        AnsiConsole.MarkupLine($"Aliases for '{Markup.Escape(tag.Name)}':");
        foreach (string alias in aliases)
        {
            AnsiConsole.WriteLine($"  {alias}");
        }

        return 0;
    }
}
