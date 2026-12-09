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

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, AliasAddSettings settings, CancellationToken cancellationToken)
    {
        Tag? tag = TagCliSupport.ResolveTag(_library, settings.Tag);
        if (tag is null)
        {
            TagCliSupport.ReportTagNotFound(settings.Tag, settings.Json);
            return 1;
        }

        string canonical = TagFormatter.CanonicalizeName(settings.Alias);
        if (canonical.Length == 0)
        {
            return Fail(settings.Json, "Alias must not be empty.");
        }

        if (!_library.AddTagAlias(tag.Id, canonical))
        {
            return Fail(settings.Json, $"Could not add alias '{canonical}' — it is already in use by a tag or another alias.");
        }

        if (settings.Json)
        {
            CliHelpers.WriteJson(new { added = true, tag = tag.Name, tagId = tag.Id, alias = canonical });
            return 0;
        }

        AnsiConsole.MarkupLine($"[green]Added alias[/] '{Markup.Escape(canonical)}' to tag '{Markup.Escape(tag.Name)}'");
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
