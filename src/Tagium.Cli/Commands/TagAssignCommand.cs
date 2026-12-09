using Spectre.Console.Cli;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Metadata;

namespace Tagium.Cli.Commands;

public sealed class TagAssignCommand : AsyncCommand<TagAssignCommand.TagAssignSettings>
{
    private readonly LibraryService _library;
    private readonly FileRepository _files;
    private readonly ExifToolService _exifTool;

    public TagAssignCommand(LibraryService library, FileRepository files, ExifToolService exifTool)
    {
        _library = library;
        _files = files;
        _exifTool = exifTool;
    }

    public sealed class TagAssignSettings : CommandSettings
    {
        [CommandArgument(0, "<tag>")]
        public string Tag { get; set; } = string.Empty;

        [CommandArgument(1, "<file>")]
        public string[] Files { get; set; } = [];

        [CommandOption("--json")]
        public bool Json { get; set; }
    }

    public override Task<int> ExecuteAsync(CommandContext context, TagAssignSettings settings, CancellationToken cancellationToken)
    {
        return TagCliSupport.RunAssignmentAsync(_library, _files, _exifTool, settings.Tag, settings.Files, assign: true, json: settings.Json);
    }
}
