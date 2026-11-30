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

        [CommandOption("--json")]
        public bool Json { get; set; }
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
            return Fail(settings.Json, $"Invalid path '{settings.Path}'.");
        }

        if (!Directory.Exists(full))
        {
            return Fail(settings.Json, $"Folder does not exist: {full}");
        }

        AddRootResult result = _library.AddRootWithValidation(full);
        bool ok = result.Status is AddRootStatus.Success or AddRootStatus.ConsolidatedChildren;
        if (settings.Json)
        {
            CliHelpers.WriteJson(new { added = ok, status = result.Status.ToString(), message = result.Message, path = full, consolidatedPaths = result.ConsolidatedPaths });
            return ok ? 0 : 1;
        }

        if (ok)
        {
            AnsiConsole.MarkupLine($"[green]{Markup.Escape(result.Message)}[/]");
            return 0;
        }

        AnsiConsole.MarkupLine($"[red]{Markup.Escape(result.Message)}[/]");
        return 1;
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
