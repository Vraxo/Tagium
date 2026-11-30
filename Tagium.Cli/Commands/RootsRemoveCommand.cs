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

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, RootsRemoveSettings settings, CancellationToken cancellationToken)
    {
        LibraryRoot? root = TagCliSupport.ResolveRoot(_library, settings.Root);
        if (root is null)
        {
            TagCliSupport.ReportRootNotFound(settings.Root, settings.Json);
            return 1;
        }

        bool confirmed = settings.Yes
            || (!CliHelpers.IsNonInteractive
                && AnsiConsole.Confirm($"Remove library root '{root.Path}'? All cataloged file entries under it will be removed (files on disk are untouched).", defaultValue: false));

        if (!confirmed)
        {
            if (settings.Json)
            {
                CliHelpers.WriteJson(new { cancelled = true });
                return 2;
            }

            AnsiConsole.MarkupLine("[yellow]Aborted.[/]");
            return 2;
        }

        string removedPath = root.Path;
        Guid id = root.Id;
        await Task.Run(() => _library.DeleteRoot(id, removedPath));
        if (settings.Json)
        {
            CliHelpers.WriteJson(new { removed = true, root = removedPath, rootId = id });
            return 0;
        }

        AnsiConsole.MarkupLine($"[green]Removed library root[/] '{Markup.Escape(removedPath)}'");
        return 0;
    }
}
