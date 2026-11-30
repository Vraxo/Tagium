using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class RootsRemoveCommand : AsyncCommand<RootsRemoveCommand.RootsRemoveSettings>
{
    private readonly LibraryService _library;

    public RootsRemoveCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class RootsRemoveSettings : CommandSettings
    {
        [CommandArgument(0, "<root>")]
        public string Root { get; set; } = string.Empty;

        [CommandOption("-y|--yes")]
        public bool Yes { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, RootsRemoveSettings settings, CancellationToken cancellationToken)
    {
        LibraryRoot? root = TagCliSupport.ResolveRoot(_library, settings.Root);
        if (root is null)
        {
            TagCliSupport.ReportRootNotFound(settings.Root);
            return 1;
        }

        bool confirmed = settings.Yes
            || (!Console.IsInputRedirected
                && AnsiConsole.Confirm($"Remove library root '{root.Path}'? All cataloged file entries under it will be removed (files on disk are untouched).", defaultValue: false));

        if (!confirmed)
        {
            AnsiConsole.MarkupLine("[yellow]Aborted.[/]");
            return 2;
        }

        await Task.Run(() => _library.DeleteRoot(root.Id, root.Path));
        AnsiConsole.MarkupLine($"[green]Removed library root[/] '{Markup.Escape(root.Path)}'");
        return 0;
    }
}
