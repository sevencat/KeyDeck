using System.ComponentModel;
using System.Diagnostics;

namespace KeyDeck.Core.Apps;

public static class AppLauncher
{
    public static ProcessStartInfo CreateStartInfo(
        AppEntry entry,
        bool runAsAdministrator = false,
        ProcessWindowStyle windowStyle = ProcessWindowStyle.Normal)
    {
        ArgumentNullException.ThrowIfNull(entry);

        string fileName;
        string arguments;
        string workingDirectory;

        if (entry.IsShortcut && (string.IsNullOrEmpty(entry.TargetPath) || !File.Exists(entry.TargetPath)))
        {
            // Unresolved shortcut (for example a UWP/advertised shortcut): let the shell resolve it.
            fileName = entry.SourcePath;
            arguments = string.Empty;
            workingDirectory = Path.GetDirectoryName(entry.SourcePath) ?? string.Empty;
        }
        else
        {
            fileName = entry.TargetPath ?? entry.SourcePath;
            arguments = entry.Arguments ?? string.Empty;
            workingDirectory = !string.IsNullOrEmpty(entry.WorkingDirectory)
                ? entry.WorkingDirectory!
                : Path.GetDirectoryName(fileName) ?? string.Empty;
        }

        return new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            WorkingDirectory = workingDirectory,
            UseShellExecute = true,
            Verb = runAsAdministrator ? "runas" : string.Empty,
            WindowStyle = windowStyle,
        };
    }

    public static Process? Launch(
        AppEntry entry,
        bool runAsAdministrator = false,
        ProcessWindowStyle windowStyle = ProcessWindowStyle.Normal) =>
        Process.Start(CreateStartInfo(entry, runAsAdministrator, windowStyle));
}
