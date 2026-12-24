using System.Diagnostics;
using KeyDeck.Core.Apps;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class AppLauncherTests
{
    [Fact]
    public void CreateStartInfo_Exe_UsesArgumentsAndWorkingDirectory()
    {
        var entry = new AppEntry
        {
            Name = "Demo",
            SourcePath = @"C:\Apps\Demo\demo.exe",
            TargetPath = @"C:\Apps\Demo\demo.exe",
            Arguments = "--flag value",
            WorkingDirectory = @"C:\Apps\Demo",
        };

        ProcessStartInfo info = AppLauncher.CreateStartInfo(entry);

        Assert.Equal(@"C:\Apps\Demo\demo.exe", info.FileName);
        Assert.Equal("--flag value", info.Arguments);
        Assert.Equal(@"C:\Apps\Demo", info.WorkingDirectory);
        Assert.True(info.UseShellExecute);
        Assert.Equal(string.Empty, info.Verb);
    }

    [Fact]
    public void CreateStartInfo_Exe_Elevated_SetsRunAsVerb()
    {
        var entry = new AppEntry
        {
            Name = "Demo",
            SourcePath = @"C:\Apps\Demo\demo.exe",
            TargetPath = @"C:\Apps\Demo\demo.exe",
            Arguments = "/elevate",
        };

        ProcessStartInfo info = AppLauncher.CreateStartInfo(entry, runAsAdministrator: true);

        Assert.Equal(@"C:\Apps\Demo\demo.exe", info.FileName);
        Assert.Equal("/elevate", info.Arguments);
        Assert.Equal(@"C:\Apps\Demo", info.WorkingDirectory);
        Assert.True(info.UseShellExecute);
        Assert.Equal("runas", info.Verb);
    }

    [Fact]
    public void CreateStartInfo_ResolvedShortcut_LaunchesParsedTargetWithArguments()
    {
        string targetPath = Path.Combine(Path.GetTempPath(), $"keydeck-target-{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(targetPath, []);
        try
        {
            var entry = new AppEntry
            {
                Name = "Tool",
                SourcePath = @"C:\Start Menu\Programs\Tool.lnk",
                TargetPath = targetPath,
                Arguments = "--profile work",
                WorkingDirectory = @"C:\Work",
            };

            ProcessStartInfo normal = AppLauncher.CreateStartInfo(entry);
            Assert.Equal(targetPath, normal.FileName);
            Assert.Equal("--profile work", normal.Arguments);
            Assert.Equal(@"C:\Work", normal.WorkingDirectory);
            Assert.True(normal.UseShellExecute);
            Assert.Equal(string.Empty, normal.Verb);

            ProcessStartInfo elevated = AppLauncher.CreateStartInfo(entry, runAsAdministrator: true);
            Assert.Equal(targetPath, elevated.FileName);
            Assert.Equal("runas", elevated.Verb);
        }
        finally
        {
            File.Delete(targetPath);
        }
    }

    [Fact]
    public void CreateStartInfo_UnresolvedShortcut_FallsBackToShortcutPath()
    {
        var entry = new AppEntry
        {
            Name = "Missing Target",
            SourcePath = @"C:\Start Menu\Programs\Missing Target.lnk",
            TargetPath = @"C:\Missing\app.exe",
            Arguments = "--ignored",
        };

        ProcessStartInfo info = AppLauncher.CreateStartInfo(entry);

        Assert.Equal(@"C:\Start Menu\Programs\Missing Target.lnk", info.FileName);
        Assert.Equal(string.Empty, info.Arguments);
        Assert.Equal(@"C:\Start Menu\Programs", info.WorkingDirectory);
        Assert.True(info.UseShellExecute);
        Assert.Equal(string.Empty, info.Verb);
    }

    [Fact]
    public void CreateStartInfo_UnresolvedShortcut_Elevated_UsesRunAsOnShortcut()
    {
        var entry = new AppEntry
        {
            Name = "Missing Target",
            SourcePath = @"C:\Start Menu\Programs\Missing Target.lnk",
        };

        ProcessStartInfo info = AppLauncher.CreateStartInfo(entry, runAsAdministrator: true);

        Assert.Equal(@"C:\Start Menu\Programs\Missing Target.lnk", info.FileName);
        Assert.Equal("runas", info.Verb);
        Assert.True(info.UseShellExecute);
    }

    [Fact]
    public void CreateStartInfo_WindowStyle_DefaultsToNormalAndMapsRequestedStyle()
    {
        var entry = new AppEntry
        {
            Name = "Demo",
            SourcePath = @"C:\Apps\Demo\demo.exe",
            TargetPath = @"C:\Apps\Demo\demo.exe",
        };

        Assert.Equal(ProcessWindowStyle.Normal, AppLauncher.CreateStartInfo(entry).WindowStyle);
        Assert.Equal(
            ProcessWindowStyle.Maximized,
            AppLauncher.CreateStartInfo(entry, windowStyle: ProcessWindowStyle.Maximized).WindowStyle);
        Assert.Equal(
            ProcessWindowStyle.Minimized,
            AppLauncher.CreateStartInfo(entry, runAsAdministrator: true, windowStyle: ProcessWindowStyle.Minimized).WindowStyle);
    }
}
