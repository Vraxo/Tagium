using Spectre.Console.Cli;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class RootDisableCommand : Command<RootDisableCommand.RootDisableSettings>
{
    private readonly LibraryService _library;

    public RootDisableCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class RootDisableSettings : CommandSettings
    {
        [CommandArgument(0, "<root>")]
        public string Root { get; set; } = string.Empty;

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, RootDisableSettings settings, CancellationToken cancellationToken)
    {
        return TagCliSupport.SetRootEnabled(_library, settings.Root, enabled: false, json: settings.Json);
    }
}
