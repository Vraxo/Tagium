using NativeFileDialogs.Net;
using Photino.NET;
using Tagium.Photino.Blazor.AppShell;

namespace Tagium.Photino.Blazor;

public class FileDialogService
{
    public static async Task<string[]?> OpenFilesAsync()
    {
        PhotinoWindow? owner = GetOwnerWindow();
        if (owner is not null)
        {
            try
            {
                string[] results = await owner.ShowOpenFileAsync(
                    title: "Select Library Database Backup",
                    multiSelect: true);

                return results.Length > 0 ? results : null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FileDialog] Native file picker failed, falling back to Nfd: {ex.Message}");
            }
        }

        NfdStatus result = Nfd.OpenDialogMultiple(out string[] paths, null, null);

        return result == NfdStatus.Ok
            ? paths
            : null;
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

        NfdStatus result = Nfd.PickFolder(out string path, null);

        return result == NfdStatus.Ok
            ? path
            : null;
    }

    private static PhotinoWindow? GetOwnerWindow()
    {
        // Prefer the window that hosts the Settings UI (the picker is opened from
        // Settings); fall back to the main window so the dialog is still parented.
        return Program.SettingsWindowNative ?? Program.MainWindow;
    }
}
