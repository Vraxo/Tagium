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

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, TagRenameSettings settings, CancellationToken cancellationToken)
    {
        Tag? tag = TagCliSupport.ResolveTag(_library, settings.Tag);
        if (tag is null)
        {
            TagCliSupport.ReportTagNotFound(settings.Tag, settings.Json);
            return 1;
        }

        string newName = TagFormatter.CanonicalizeName(settings.NewName);
        if (newName.Length == 0)
        {
            return Fail(settings.Json, "New tag name must not be empty.");
        }

        if (string.Equals(tag.Name, newName, StringComparison.Ordinal))
        {
            if (settings.Json)
            {
                CliHelpers.WriteJson(new { changed = false, name = newName, embeddedWritesFailed = 0 });
            }
            else
            {
                AnsiConsole.MarkupLine($"[dim]Nothing to do; the tag is already named '{Markup.Escape(newName)}'.[/]");
            }

            return 0;
        }

        if (_library.ResolveTagId(newName) is not null)
        {
            return Fail(settings.Json, $"A tag or alias named '{newName}' already exists; choose another name.");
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
                return Fail(settings.Json, "Rename did not stick — the name may have been taken.");
            }

            if (!settings.Json)
            {
                AnsiConsole.MarkupLine($"[green]Renamed tag[/] '{Markup.Escape(oldName)}' → '{Markup.Escape(newName)}'");
            }

            int embeddedWritesFailed = await TagCliSupport.WaitForWritebackAsync(_library, affectedFiles, () => failed, _exifTool.IsEnabled, settings.Json);
            if (settings.Json)
            {
                CliHelpers.WriteJson(new { changed = true, id = tag.Id, oldName, newName, affectedFiles, embeddedWritesFailed });
                return 0;
            }

            return 0;
        }
        finally
        {
            _library.TagSyncFailed -= OnFailed;
        }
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
