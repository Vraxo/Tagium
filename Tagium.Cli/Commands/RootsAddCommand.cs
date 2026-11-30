using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;

namespace Tagium.Cli.Commands;

public sealed class RootsAddCommand : Command<RootsAddCommand.RootsAddSettings>
{
    private readonly LibraryService _library;

    public RootsAddCommand(LibraryService library)
    {
        _library = library;
    }

    public sealed class RootsAddSettings : CommandSettings
    {
        [CommandArgument(0, "<path>")]
        public string Path { get; set; } = string.Empty;
    }

    public override int Execute(CommandContext context, RootsAddSettings settings, CancellationToken cancellationToken)
    {
        string full;
        try
        {
            full = System.IO.Path.GetFullPath(settings.Path);
        }
        catch (Exception)
        {
            AnsiConsole.MarkupLine($"[red]Invalid path '{Markup.Escape(settings.Path)}'.[/]");
            return 1;
        }

        if (!Directory.Exists(full))
        {
            AnsiConsole.MarkupLine($"[red]Folder does not exist:[/] {Markup.Escape(full)}");
            return 1;
        }

        AddRootResult result = _library.AddRootWithValidation(full);
        if (result.Status is AddRootStatus.Success or AddRootStatus.ConsolidatedChildren)
        {
            AnsiConsole.MarkupLine($"[green]{Markup.Escape(result.Message)}[/]");
            return 0;
        }

        AnsiConsole.MarkupLine($"[red]{Markup.Escape(result.Message)}[/]");
        return 1;
    }
}
