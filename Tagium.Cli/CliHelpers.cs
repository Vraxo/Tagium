using System.Text.Json;
using Spectre.Console;

namespace Tagium.Cli;

internal static class CliHelpers
{
    /// <summary>
    /// True when stdin cannot prompt (redirected input, or a CI-style environment). In this
    /// state destructive commands must not block on a confirm; they either have --yes or abort.
    /// </summary>
    public static bool IsNonInteractive =>
        Console.IsInputRedirected
        || string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Environment.GetEnvironmentVariable("CI"), "1", StringComparison.OrdinalIgnoreCase);

    public static void WriteJson(object payload) =>
        AnsiConsole.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));

    public static string GetDefaultOutputDirectory()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        return string.IsNullOrWhiteSpace(desktop) ? AppContext.BaseDirectory : desktop;
    }

    public static string ResolveOutputPath(string? output, string defaultFileName)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return Path.Combine(GetDefaultOutputDirectory(), defaultFileName);
        }

        string full = Path.GetFullPath(output);

        if (output.EndsWith(Path.DirectorySeparatorChar)
            || output.EndsWith(Path.AltDirectorySeparatorChar)
            || Directory.Exists(full))
        {
            return Path.Combine(full, defaultFileName);
        }

        return full;
    }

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
