using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Metadata;
using Tagium.Core.Tags;

namespace Tagium.Cli.Commands;

public sealed class TagDeleteCommand : AsyncCommand<TagDeleteCommand.TagDeleteSettings>
{
    private readonly LibraryService _library;
    private readonly ExifToolService _exifTool;

    public TagDeleteCommand(LibraryService library, ExifToolService exifTool)
    {
        _library = library;
        _exifTool = exifTool;
    }

    public sealed class TagDeleteSettings : CommandSettings
    {
        [CommandArgument(0, "<tag>")]
        public string Tag { get; set; } = string.Empty;

        [CommandOption("-y|--yes")]
        public bool Yes { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, TagDeleteSettings settings, CancellationToken cancellationToken)
    {
        Tag? tag = TagCliSupport.ResolveTag(_library, settings.Tag);
        if (tag is null)
        {
            TagCliSupport.ReportTagNotFound(settings.Tag);
            return 1;
        }

        bool confirmed = settings.Yes
            || (!Console.IsInputRedirected
                && AnsiConsole.Confirm($"Delete tag '{tag.Name}'? It is assigned to {tag.FileCount} file(s); their embedded keywords will be rewritten without it. Files on disk are otherwise untouched.", defaultValue: false));

        if (!confirmed)
        {
            AnsiConsole.MarkupLine("[yellow]Aborted.[/]");
            return 2;
        }

        string name = tag.Name;
        int affectedFiles = tag.FileCount;
        int failed = 0;
        void OnFailed(int batchFailed, FileSyncBatch batch) => failed += batchFailed;

        _library.TagSyncFailed += OnFailed;
        try
        {
            _library.DeleteTag(tag.Id);
            AnsiConsole.MarkupLine($"[green]Deleted tag[/] '{Markup.Escape(name)}' ({affectedFiles} file(s) untagged).");
            await TagCliSupport.WaitForWritebackAsync(_library, affectedFiles, () => failed, _exifTool.IsEnabled);
            return 0;
        }
        finally
        {
            _library.TagSyncFailed -= OnFailed;
        }
    }
}
