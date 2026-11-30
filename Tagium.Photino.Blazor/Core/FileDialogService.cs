using NativeFileDialogs.Net;
using Photino.NET;
using Tagium.Photino.Blazor.AppShell;

namespace Tagium.Photino.Blazor;

public class FileDialogService
{
    public static async Task<string[]?> OpenFilesAsync(bool multiSelect = false)
    {
        PhotinoWindow? owner = GetOwnerWindow();
        if (owner is not null)
        {
            try
            {
                string[] results = await owner.ShowOpenFileAsync(
                    title: "Select Library Database Backup",
                    multiSelect: multiSelect);

                return results.Length > 0 ? results : null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FileDialog] Native file picker failed, falling back to Nfd: {ex.Message}");
            }
        }

        if (multiSelect)
        {
            NfdStatus multi = Nfd.OpenDialogMultiple(out string[]? paths, null, null);
            return multi == NfdStatus.Ok ? paths : null;
        }

        NfdStatus single = Nfd.OpenDialog(out string? path, null, null);
        return single == NfdStatus.Ok && !string.IsNullOrEmpty(path) ? [path] : null;
    }

    public static async Task<string?> PickFolderAsync()
    {
        PhotinoWindow? owner = GetOwnerWindow();
        if (owner is not null)
        {
            try
            {
                string[] results = await owner.ShowOpenFolderAsync(
                    title: "Select Library Folder");

                return results.Length > 0 ? results[0] : null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FileDialog] Native folder picker failed, falling back to Nfd: {ex.Message}");
            }
        }

        NfdStatus result = Nfd.PickFolder(out string? path, null);

        return result == NfdStatus.Ok
            ? path
            : null;
    }

    /// <summary>
    /// Shows a save-file dialog. <paramref name="defaultDirectory"/> preselects the folder
    /// (e.g. the desktop) and <paramref name="suggestedFileName"/> prefills the file name.
    /// Returns the chosen path, or null when the user cancels or no dialog is available.
    /// </summary>
    public static async Task<string?> SaveFileAsync(string title, string defaultDirectory, string suggestedFileName, (string Name, string[] Extensions)[] filters)
    {
        PhotinoWindow? owner = GetOwnerWindow();
        if (owner is not null)
        {
            try
            {
                // Photino can't prefill a file name; the selected file type still auto-appends its extension.
                string? result = await owner.ShowSaveFileAsync(title, defaultDirectory, filters);
                return string.IsNullOrWhiteSpace(result) ? null : result;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FileDialog] Native save dialog failed, falling back to Nfd: {ex.Message}");
            }
        }

        Dictionary<string, string> nfdFilters = filters.ToDictionary(
            filter => filter.Name,
            filter => string.Join(",", filter.Extensions));

        NfdStatus resultStatus = Nfd.SaveDialog(out string? path, nfdFilters, suggestedFileName, defaultDirectory);
        return resultStatus == NfdStatus.Ok ? path : null;
    }

    private static PhotinoWindow? GetOwnerWindow()
    {
        // Prefer the window that hosts the Settings UI (the picker is opened from
        // Settings); fall back to the main window so the dialog is still parented.
        return Program.SettingsWindowNative ?? Program.MainWindow;
    }
}
