using KeyDeck.Core.Apps;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class StartMenuScannerTests
{
    [Fact]
    public void ScanDirectories_ScansNestedShortcutsAndExecutables()
    {
        string root = CreateTempDirectory();
        try
        {
            string nested = Path.Combine(root, "Nested");
            Directory.CreateDirectory(nested);

            string shortcutPath = Path.Combine(nested, "Visual Studio Code.lnk");
            File.WriteAllBytes(shortcutPath, ShellLinkTestBuilder.Build(
                localBasePath: @"C:\Apps\VSCode\Code.exe",
                arguments: "--new-window",
                workingDirectory: @"C:\Apps\VSCode",
                description: "Code editor",
                iconLocation: @"C:\Apps\VSCode\Code.exe"));
            File.WriteAllBytes(Path.Combine(root, "Notepad.exe"), []);
            File.WriteAllBytes(Path.Combine(root, "ignore.txt"), []);
            File.WriteAllBytes(Path.Combine(root, "Broken.lnk"), [1, 2, 3]);

            IReadOnlyList<AppEntry> entries = StartMenuScanner.ScanDirectories([root]);

            Assert.Equal(["Notepad", "Visual Studio Code"], entries.Select(e => e.Name).ToArray());

            AppEntry shortcut = entries[1];
            Assert.True(shortcut.IsShortcut);
            Assert.Equal(shortcutPath, shortcut.SourcePath);
            Assert.Equal(@"C:\Apps\VSCode\Code.exe", shortcut.TargetPath);
            Assert.Equal("--new-window", shortcut.Arguments);
            Assert.Equal(@"C:\Apps\VSCode", shortcut.WorkingDirectory);
            Assert.Equal("Code editor", shortcut.Description);
            Assert.Equal(@"C:\Apps\VSCode\Code.exe", shortcut.IconLocation);

            AppEntry exe = entries[0];
            Assert.False(exe.IsShortcut);
            Assert.Equal(Path.Combine(root, "Notepad.exe"), exe.TargetPath);
            Assert.Equal(root, exe.WorkingDirectory);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ScanDirectories_FiltersUninstallersWhenEnabled()
    {
        string root = CreateTempDirectory();
        try
        {
            File.WriteAllBytes(Path.Combine(root, "Demo.lnk"), ShellLinkTestBuilder.Build(localBasePath: @"C:\Apps\Demo\Demo.exe"));
            File.WriteAllBytes(Path.Combine(root, "Uninstall Demo.lnk"), ShellLinkTestBuilder.Build(localBasePath: @"C:\Apps\Demo\unins000.exe"));
            File.WriteAllBytes(Path.Combine(root, "unins000.exe"), []);
            File.WriteAllBytes(Path.Combine(root, "卸载 Demo.lnk"), ShellLinkTestBuilder.Build(localBasePath: @"C:\Apps\Other\other.exe"));

            var filtered = StartMenuScanner.ScanDirectories([root], hideUninstallers: true);
            Assert.Equal(["Demo"], filtered.Select(e => e.Name).ToArray());

            var unfiltered = StartMenuScanner.ScanDirectories([root], hideUninstallers: false);
            Assert.Equal(
                ["Demo", "unins000", "Uninstall Demo", "卸载 Demo"],
                unfiltered.Select(e => e.Name).ToArray());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ScanDirectories_DeduplicatesSameTargetAndArgumentsPreferringShortcut()
    {
        string root = CreateTempDirectory();
        try
        {
            File.WriteAllBytes(Path.Combine(root, "App B.lnk"), ShellLinkTestBuilder.Build(localBasePath: @"C:\Apps\App\app.exe"));
            File.WriteAllBytes(Path.Combine(root, "App A.lnk"), ShellLinkTestBuilder.Build(localBasePath: @"C:\Apps\App\app.exe"));
            File.WriteAllBytes(Path.Combine(root, "App A2.lnk"), ShellLinkTestBuilder.Build(localBasePath: @"C:\Apps\App\app.exe", arguments: "--other"));

            IReadOnlyList<AppEntry> entries = StartMenuScanner.ScanDirectories([root]);

            Assert.Equal(2, entries.Count);
            AppEntry first = Assert.Single(entries, e => e.Name == "App A2");
            Assert.Equal("--other", first.Arguments);
            Assert.Contains(entries, e => e.Name == "App A" && e.IsShortcut);
            Assert.DoesNotContain(entries, e => e.Name == "App B");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ScanDirectories_ExcludesConfiguredDirectories()
    {
        string root = CreateTempDirectory();
        try
        {
            string startup = Path.Combine(root, "Startup");
            Directory.CreateDirectory(startup);
            File.WriteAllBytes(Path.Combine(startup, "Auto.lnk"), ShellLinkTestBuilder.Build(localBasePath: @"C:\Apps\Auto\auto.exe"));
            File.WriteAllBytes(Path.Combine(root, "Normal.lnk"), ShellLinkTestBuilder.Build(localBasePath: @"C:\Apps\Normal\normal.exe"));

            IReadOnlyList<AppEntry> entries = StartMenuScanner.ScanDirectories([root], excludedDirectories: [startup]);

            Assert.Equal(["Normal"], entries.Select(e => e.Name).ToArray());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ScanDirectories_ExpandsEnvironmentVariablesAndFallsBackToRelativePath()
    {
        string root = CreateTempDirectory();
        try
        {
            string relativeTarget = Path.Combine(root, "bin", "tool.exe");
            File.WriteAllBytes(Path.Combine(root, "Relative.lnk"), ShellLinkTestBuilder.Build(
                relativePath: @"bin\tool.exe"));
            File.WriteAllBytes(Path.Combine(root, "Env.lnk"), ShellLinkTestBuilder.Build(
                localBasePath: @"%WINDIR%\System32\notepad.exe"));

            IReadOnlyList<AppEntry> entries = StartMenuScanner.ScanDirectories([root]);

            AppEntry env = Assert.Single(entries, e => e.Name == "Env");
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "notepad.exe"), env.TargetPath);

            AppEntry relative = Assert.Single(entries, e => e.Name == "Relative");
            Assert.Equal(Path.GetFullPath(relativeTarget), relative.TargetPath);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "KeyDeckTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
