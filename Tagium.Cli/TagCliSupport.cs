using System.Text.RegularExpressions;
using Spectre.Console;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Metadata;
using Tagium.Core.Tags;

namespace Tagium.Cli;

/// <summary>
/// What a canonical name collides with in the tag space: a tag of that name,
/// or an alias of another tag.
/// </summary>
internal sealed record NameConflict(string Kind, Guid TagId, string TagName, int FileCount);

internal static class TagCliSupport
{
    public static Tag? ResolveTag(LibraryService library, string input)
    {
        string trimmed = input.Trim();
        List<Tag> tags = library.GetTags();
        if (Guid.TryParse(trimmed, out Guid id))
        {
            return tags.FirstOrDefault(tag => tag.Id == id);
        }

        return tags.FirstOrDefault(tag => string.Equals(tag.Name, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public static void ReportTagNotFound(string input, bool json = false)
    {
        string message = $"No tag '{input}' found. Tags are matched by exact name or full id; aliases are not accepted as tag identifiers.";
        if (json)
        {
            CliHelpers.WriteJson(new { error = message, tag = input });
            return;
        }

        AnsiConsole.MarkupLine($"[red]No tag '{Markup.Escape(input)}' found.[/] Tags are matched by exact name or full id; aliases are not accepted as tag identifiers.");
    }

    /// <summary>
    /// Refines a canonical-name collision (as already detected by ResolveTagId) into what it
    /// collides with: a tag of that name, or an alias owned by another tag. Returns null only
    /// in a race where the conflict vanished between checks.
    /// </summary>
    public static NameConflict? ResolveNameConflict(LibraryService library, string canonical)
    {
        List<Tag> tags = library.GetTags();
        Tag? direct = tags.FirstOrDefault(tag => string.Equals(tag.Name, canonical, StringComparison.OrdinalIgnoreCase));
        if (direct is not null)
        {
            return new NameConflict("tag", direct.Id, direct.Name, direct.FileCount);
        }

        foreach (Tag tag in tags)
        {
            if (library.GetAliases(tag.Id).Contains(canonical, StringComparer.OrdinalIgnoreCase))
            {
                return new NameConflict("alias", tag.Id, tag.Name, tag.FileCount);
            }
        }

        return null;
    }

    public static (List<FileEntry> Resolved, List<string> Unknown) ResolveFiles(FileRepository files, IReadOnlyList<string> paths)
    {
        List<FileEntry> resolved = [];
        List<string> unknown = [];
        foreach (string path in paths)
        {
            string full;
            try
            {
                full = Path.GetFullPath(path);
            }
            catch (Exception)
            {
                unknown.Add(path);
                continue;
            }

            FileEntry? entry = files.GetByPath(full);
            if (entry is null)
            {
                unknown.Add(path);
            }
            else
            {
                resolved.Add(entry);
            }
        }

        return (resolved, unknown);
    }

    /// <summary>
    /// Waits for the embedded-metadata write-back queue to drain. Returns the number of files
    /// whose embedded keywords could not be written (0 when ExifTool is unavailable or everything
    /// succeeded, so callers treat "ExifTool disabled" as non-fatal but still count real failures).
    /// In JSON mode no markup is printed; callers surface the count in their payload instead.
    /// </summary>
    public static async Task<int> WaitForWritebackAsync(LibraryService library, int rewrittenCount, Func<int> failedWrites, bool exifToolEnabled, bool json = false)
    {
        if (rewrittenCount <= 0)
        {
            return 0;
        }

        if (!exifToolEnabled)
        {
            if (!json)
            {
                AnsiConsole.MarkupLine("[dim]ExifTool unavailable; embedded keywords were not updated (the catalog is authoritative).[/]");
            }

            return 0;
        }

        DateTime deadline = DateTime.UtcNow + TimeSpan.FromMinutes(10);
        bool drained = false;
        while (DateTime.UtcNow < deadline)
        {
            if (!library.IsTagSyncRunning && library.TagSyncTotal == 0)
            {
                drained = true;
                break;
            }

            await Task.Delay(100);
        }

        int failed = failedWrites();
        if (!drained)
        {
            if (!json)
            {
                AnsiConsole.MarkupLine("[yellow]Timed out waiting for embedded keyword writes to finish. The catalog is authoritative.[/]");
            }

            return failed;
        }

        if (failed > 0)
        {
            if (!json)
            {
                AnsiConsole.MarkupLine($"[yellow]{failed} of {rewrittenCount} file(s) could not be written; their embedded keywords keep the old catalog state. The catalog is authoritative.[/]");
            }

            return failed;
        }

        if (!json)
        {
            AnsiConsole.MarkupLine($"[green]Embedded keywords updated in {rewrittenCount} file(s).[/]");
        }

        return 0;
    }

    public static async Task<int> RunAssignmentAsync(
        LibraryService library,
        FileRepository files,
        ExifToolService exifTool,
        string tagInput,
        IReadOnlyList<string> fileArgs,
        bool assign,
        bool json = false)
    {
        Tag? tag = ResolveTag(library, tagInput);
        if (tag is null)
        {
            ReportTagNotFound(tagInput, json);
            return 1;
        }

        if (fileArgs.Count == 0)
        {
            if (json)
            {
                CliHelpers.WriteJson(new { error = "Provide at least one file." });
            }
            else
            {
                AnsiConsole.MarkupLine("[red]Provide at least one file.[/]");
            }

            return 1;
        }

        (List<FileEntry> resolved, List<string> unknown) = ResolveFiles(files, fileArgs);
        if (unknown.Count > 0)
        {
            if (json)
            {
                CliHelpers.WriteJson(new { error = "Files not in the catalog; run tagium scan first.", unknown });
                return 1;
            }

            foreach (string path in unknown)
            {
                AnsiConsole.MarkupLine($"[red]Not in the catalog:[/] {Markup.Escape(path)}");
            }

            AnsiConsole.MarkupLine("[dim]Files are cataloged by scanning library roots; run tagium scan first.[/]");
            return 1;
        }

        List<FileEntry> toModify = [];
        int skipped = 0;
        foreach (FileEntry entry in resolved)
        {
            bool hasTag = library.GetTagsForFile(entry.Id).Any(t => t.Id == tag.Id);
            if (hasTag == assign)
            {
                skipped++;
            }
            else
            {
                toModify.Add(entry);
            }
        }

        if (toModify.Count == 0)
        {
            if (json)
            {
                CliHelpers.WriteJson(new { updated = 0, skipped, embeddedWritesFailed = 0 });
                return 0;
            }

            AnsiConsole.MarkupLine(assign
                ? $"[dim]Nothing to do — all {skipped} file(s) already carry '{Markup.Escape(tag.Name)}'.[/]"
                : $"[dim]Nothing to do — none of the {skipped} file(s) carry '{Markup.Escape(tag.Name)}'.[/]");
            return 0;
        }

        int failed = 0;
        void OnFailed(int batchFailed, FileSyncBatch batch) => failed += batchFailed;

        library.TagSyncFailed += OnFailed;
        try
        {
            if (assign)
            {
                library.AddTagToFiles(toModify.Select(entry => entry.Id), tag.Id);
            }
            else
            {
                library.RemoveTagFromFiles(toModify.Select(entry => entry.Id), tag.Id);
            }

            string skippedNote = skipped > 0
                ? assign ? $" ({skipped} already had it)" : $" ({skipped} did not have it)"
                : string.Empty;
            if (!json)
            {
                AnsiConsole.MarkupLine(assign
                    ? $"[green]Tagged[/] {toModify.Count} file(s) with '{Markup.Escape(tag.Name)}'{skippedNote}"
                    : $"[green]Removed tag[/] '{Markup.Escape(tag.Name)}' from {toModify.Count} file(s){skippedNote}");
            }

            int embeddedWritesFailed = await WaitForWritebackAsync(library, toModify.Count, () => failed, exifTool.IsEnabled, json);
            if (json)
            {
                CliHelpers.WriteJson(new { updated = toModify.Count, skipped, embeddedWritesFailed });
                return 0;
            }

            return 0;
        }
        finally
        {
            library.TagSyncFailed -= OnFailed;
        }
    }

    public static LibraryRoot? ResolveRoot(LibraryService library, string input)
    {
        string trimmed = input.Trim();
        List<LibraryRoot> roots = library.GetRoots();
        if (Guid.TryParse(trimmed, out Guid id))
        {
            return roots.FirstOrDefault(root => root.Id == id);
        }

        string full = trimmed;
        try
        {
            full = Path.GetFullPath(trimmed);
        }
        catch (Exception)
        {
        }

        string normalized = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return roots.FirstOrDefault(root => string.Equals(
            root.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            normalized, StringComparison.OrdinalIgnoreCase));
    }

    public static void ReportRootNotFound(string input, bool json = false)
    {
        string message = $"No library root '{input}' found. Roots are matched by full path or full id.";
        if (json)
        {
            CliHelpers.WriteJson(new { error = message, root = input });
            return;
        }

        AnsiConsole.MarkupLine($"[red]No library root '{Markup.Escape(input)}' found.[/] Roots are matched by full path or full id.");
    }

    public static int SetRootEnabled(LibraryService library, string input, bool enabled, bool json = false)
    {
        LibraryRoot? root = ResolveRoot(library, input);
        if (root is null)
        {
            ReportRootNotFound(input, json);
            return 1;
        }

        if (root.IsEnabled == enabled)
        {
            if (json)
            {
                CliHelpers.WriteJson(new { updated = false, enabled, root = root.Path, rootId = root.Id });
            }
            else
            {
                AnsiConsole.MarkupLine($"[dim]Root '{Markup.Escape(root.Path)}' is already {(enabled ? "enabled" : "disabled")}.[/]");
            }

            return 0;
        }

        root.IsEnabled = enabled;
        library.UpdateRoot(root);
        if (json)
        {
            CliHelpers.WriteJson(new { updated = true, enabled, root = root.Path, rootId = root.Id });
        }
        else
        {
            AnsiConsole.MarkupLine(enabled
                ? $"[green]Enabled library root[/] '{Markup.Escape(root.Path)}'"
                : $"[yellow]Disabled library root[/] '{Markup.Escape(root.Path)}'");
        }

        return 0;
    }

    public static string SafeColor(string? colorHex)
    {
        return Regex.IsMatch(colorHex ?? string.Empty, "^#[0-9a-fA-F]{6}$") ? colorHex! : "#757575";
    }
}
