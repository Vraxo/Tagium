using Spectre.Console;
using Spectre.Console.Cli;
using Tagium.Core.Library;
using Tagium.Core.Metadata;
using Tagium.Core.Tags;

namespace Tagium.Cli.Commands;

public sealed class TagRenameCommand : AsyncCommand<TagRenameCommand.TagRenameSettings>
{
    private readonly LibraryService _library;
    private readonly ExifToolService _exifTool;

    public TagRenameCommand(LibraryService library, ExifToolService exifTool)
    {
        _library = library;
        _exifTool = exifTool;
    }

    public sealed class TagRenameSettings : CommandSettings
    {
        [CommandArgument(0, "<tag>")]
        public string Tag { get; set; } = string.Empty;

        [CommandArgument(1, "<new-name>")]
        public string NewName { get; set; } = string.Empty;
    }

    public override async Task<int> ExecuteAsync(CommandContext context, TagRenameSettings settings, CancellationToken cancellationToken)
    {
        Tag? tag = TagCliSupport.ResolveTag(_library, settings.Tag);
        if (tag is null)
        {
            TagCliSupport.ReportTagNotFound(settings.Tag);
            return 1;
        }

        string newName = TagFormatter.CanonicalizeName(settings.NewName);
        if (newName.Length == 0)
        {
            AnsiConsole.MarkupLine("[red]New tag name must not be empty.[/]");
            return 1;
        }

        if (string.Equals(tag.Name, newName, StringComparison.Ordinal))
        {
            AnsiConsole.MarkupLine($"[dim]Nothing to do; the tag is already named '{Markup.Escape(newName)}'.[/]");
            return 0;
        }

        if (_library.ResolveTagId(newName) is not null)
        {
            AnsiConsole.MarkupLine($"[red]A tag or alias named '{Markup.Escape(newName)}' already exists; choose another name.[/]");
            return 1;
        }

        string oldName = tag.Name;
        int affectedFiles = tag.FileCount;
        int failed = 0;
        void OnFailed(int batchFailed, FileSyncBatch batch) => failed += batchFailed;

        _library.TagSyncFailed += OnFailed;
        try
        {
            tag.Name = newName;
            _library.UpdateTag(tag);

            Tag? updated = _library.GetTags().FirstOrDefault(t => t.Id == tag.Id);
            if (updated is null || !string.Equals(updated.Name, newName, StringComparison.Ordinal))
            {
                AnsiConsole.MarkupLine("[red]Rename did not stick — the name may have been taken.[/]");
                return 1;
            }

            AnsiConsole.MarkupLine($"[green]Renamed tag[/] '{Markup.Escape(oldName)}' → '{Markup.Escape(newName)}'");
            await TagCliSupport.WaitForWritebackAsync(_library, affectedFiles, () => failed, _exifTool.IsEnabled);
            return 0;
        }
        finally
        {
            _library.TagSyncFailed -= OnFailed;
        }
    }
}
