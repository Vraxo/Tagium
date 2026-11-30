namespace Tagium.Cli;

internal static class CliHelpers
{
    /// <summary>Default directory exports and backups are written to when the user doesn't pick one.</summary>
    public static string GetDefaultOutputDirectory()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        return string.IsNullOrWhiteSpace(desktop) ? AppContext.BaseDirectory : desktop;
    }

    /// <summary>Resolves <paramref name="output"/> to a full file path, defaulting the directory and file name.</summary>
    public static string ResolveOutputPath(string? output, string defaultFileName)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return Path.Combine(GetDefaultOutputDirectory(), defaultFileName);
        }

        string full = Path.GetFullPath(output);

        // A trailing slash or an existing directory means "put the default file in here".
        if (output.EndsWith(Path.DirectorySeparatorChar)
            || output.EndsWith(Path.AltDirectorySeparatorChar)
            || Directory.Exists(full))
        {
            return Path.Combine(full, defaultFileName);
        }

        return full;
    }

    /// <summary>Creates the parent directory of <paramref name="path"/> when it doesn't exist yet.</summary>
    public static void EnsureParentDirectory(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    public static string HumanizeBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:0.#} {units[unit]}";
    }
}
