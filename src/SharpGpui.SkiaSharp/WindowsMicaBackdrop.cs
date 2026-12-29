using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SharpGpui.SkiaSharp;

/// <summary>
/// Applies the Windows 11 Mica system backdrop to a native window, mirroring
/// Tagium.Photino.Blazor's WindowsMicaWindow: extend the DWM frame into the
/// client area with -1 margins, then set DWMWA_SYSTEMBACKDROP_TYPE to
/// DWMSBT_MAINWINDOW (Mica). The opaque client rendering is unaffected; the
/// native title bar/frame picks up the Mica material. No-op on non-Windows
/// platforms and on Windows builds before 22621 (22H2), where the system
/// backdrop attribute does not exist.
/// </summary>
internal static class WindowsMicaBackdrop
{
    private const int DwmwaSystemBackdropType = 38;
    private const int DwmsbtMainWindow = 2;

    public static bool TryApply(IntPtr windowHandle)
    {
        if (windowHandle == IntPtr.Zero
            || !OperatingSystem.IsWindows()
            || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
        {
            return false;
        }

        try
        {
            var margins = new Margins
            {
                Left = -1,
                Right = -1,
                Top = -1,
                Bottom = -1
            };

            int frameResult = DwmExtendFrameIntoClientArea(windowHandle, ref margins);
            if (frameResult < 0)
            {
                Debug.WriteLine($"SharpGpui: DwmExtendFrameIntoClientArea failed. HRESULT 0x{frameResult:X8}");
            }

            int backdropType = DwmsbtMainWindow;
            int backdropResult = DwmSetWindowAttribute(
                windowHandle,
                DwmwaSystemBackdropType,
                ref backdropType,
                sizeof(int));

            if (backdropResult < 0)
            {
                Debug.WriteLine($"SharpGpui: DwmSetWindowAttribute (Mica) failed. HRESULT 0x{backdropResult:X8}");
            }

            return frameResult >= 0 && backdropResult >= 0;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SharpGpui: applying Mica backdrop failed. {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Resolves the HWND of this process's Silk/GLFW window by enumerating
    /// top-level windows owned by the current process and matching the title
    /// (avoids mistaking a terminal's console window for the app window).
    /// Falls back to finding by title, then to the process main window.
    /// </summary>
    public static IntPtr ResolveCurrentProcessWindowHandle(string? title)
    {
        if (!string.IsNullOrEmpty(title))
        {
            try
            {
                uint pid = (uint)Environment.ProcessId;
                IntPtr found = IntPtr.Zero;

                bool EnumCallback(IntPtr hWnd, IntPtr _)
                {
                    GetWindowThreadProcessId(hWnd, out uint ownerPid);
                    if (ownerPid != pid)
                    {
                        return true;
                    }

                    var buffer = new System.Text.StringBuilder(512);
                    int length = GetWindowTextW(hWnd, buffer, buffer.Capacity);
                    if (length > 0 && string.Equals(buffer.ToString(), title, StringComparison.Ordinal))
                    {
                        found = hWnd;
                        return false;
                    }

                    return true;
                }

                _ = EnumWindows(EnumCallback, IntPtr.Zero);
                if (found != IntPtr.Zero)
                {
                    return found;
                }

                IntPtr byTitle = FindWindowW(null, title);
                if (byTitle != IntPtr.Zero)
                {
                    return byTitle;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"SharpGpui: enumerating windows failed. {ex.Message}");
            }
        }

        try
        {
            return Process.GetCurrentProcess().MainWindowHandle;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SharpGpui: getting main window handle failed. {ex.Message}");
            return IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmExtendFrameIntoClientArea(
        IntPtr windowHandle,
        ref Margins margins);

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr windowHandle,
        int attribute,
        ref int attributeValue,
        int attributeSize);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindowW(string? className, string windowName);

    private delegate bool EnumWindowsProc(IntPtr windowHandle, IntPtr param);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr param);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(IntPtr windowHandle, System.Text.StringBuilder text, int maxCount);
}
