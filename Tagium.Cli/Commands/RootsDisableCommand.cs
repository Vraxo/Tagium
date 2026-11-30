using Spectre.Console.Cli;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class RootsDisableCommand : Command<RootsDisableCommand.RootsDisableSettings>
{
    private readonly LibraryService _library;

    public RootsDisableCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class RootsDisableSettings : CommandSettings
    {
        [CommandArgument(0, "<root>")]
        public string Root { get; set; } = string.Empty;

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, RootsDisableSettings settings, CancellationToken cancellationToken)
    {
        return TagCliSupport.SetRootEnabled(_library, settings.Root, enabled: false, json: settings.Json);
    }
}
