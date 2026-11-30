using Spectre.Console.Cli;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Metadata;

namespace Tagium.Cli.Commands;

public sealed class TagUnassignCommand : AsyncCommand<TagUnassignCommand.TagUnassignSettings>
{
    private readonly LibraryService _library;
    private readonly FileRepository _files;
    private readonly ExifToolService _exifTool;

    public TagUnassignCommand(LibraryService library, FileRepository files, ExifToolService exifTool)
    {
        _library = library;
        _files = files;
        _exifTool = exifTool;
    }

    public sealed class TagUnassignSettings : CommandSettings
    {
        [CommandArgument(0, "<tag>")]
        public string Tag { get; set; } = string.Empty;

        [CommandArgument(1, "<file>")]
        public string[] Files { get; set; } = [];

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override Task<int> ExecuteAsync(CommandContext context, TagUnassignSettings settings, CancellationToken cancellationToken)
    {
        return TagCliSupport.RunAssignmentAsync(_library, _files, _exifTool, settings.Tag, settings.Files, assign: false, json: settings.Json);
    }
}
