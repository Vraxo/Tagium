using Spectre.Console.Cli;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class RootsEnableCommand : Command<RootsEnableCommand.RootsEnableSettings>
{
    private readonly LibraryService _library;

    public RootsEnableCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class RootsEnableSettings : CommandSettings
    {
        [CommandArgument(0, "<root>")]
        public string Root { get; set; } = string.Empty;
    }

    public override int Execute(CommandContext context, RootsEnableSettings settings, CancellationToken cancellationToken)
    {
        return TagCliSupport.SetRootEnabled(_library, settings.Root, enabled: true);
    }
}
