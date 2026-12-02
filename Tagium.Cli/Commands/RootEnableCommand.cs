using Spectre.Console.Cli;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class RootEnableCommand : Command<RootEnableCommand.RootEnableSettings>
{
    private readonly LibraryService _library;

    public RootEnableCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class RootEnableSettings : CommandSettings
    {
        [CommandArgument(0, "<root>")]
        public string Root { get; set; } = string.Empty;

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override int Execute(CommandContext context, RootEnableSettings settings, CancellationToken cancellationToken)
    {
        return TagCliSupport.SetRootEnabled(_library, settings.Root, enabled: true, json: settings.Json);
    }
}
