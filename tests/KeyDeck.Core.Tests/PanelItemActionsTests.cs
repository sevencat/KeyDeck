using System.Diagnostics;
using KeyDeck.Core.Configuration;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class PanelItemActionsTests
{
    [Fact]
    public void OpenFolder_ExistingFile_SelectsTargetInExplorer()
    {
        string directory = Path.Combine(Path.GetTempPath(), "KeyDeckActions_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string file = Path.Combine(directory, "demo.exe");
        File.WriteAllBytes(file, []);
        try
        {
            var item = new ShortcutItem { Name = "Demo", TargetPath = file };

            Assert.True(PanelItemActions.TryCreateOpenFolderStartInfo(item, out ProcessStartInfo? info, out string? error));
            Assert.Null(error);
            Assert.NotNull(info);
            Assert.Equal("explorer.exe", info!.FileName);
            Assert.True(info.UseShellExecute);
            Assert.Equal($"/select,\"{file}\"", info.Arguments);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void OpenFolder_ExistingDirectory_OpensDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "KeyDeckActions_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var item = new ShortcutItem { Name = "Folder", TargetPath = directory };

            Assert.True(PanelItemActions.TryCreateOpenFolderStartInfo(item, out ProcessStartInfo? info, out string? error));
            Assert.Null(error);
            Assert.Equal("explorer.exe", info!.FileName);
            Assert.Equal($"\"{directory}\"", info.Arguments);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void OpenFolder_MissingFileWithExistingParent_OpensParentFolder()
    {
        string directory = Path.Combine(Path.GetTempPath(), "KeyDeckActions_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string missing = Path.Combine(directory, "gone.exe");
            var item = new ShortcutItem { Name = "Gone", TargetPath = missing };

            Assert.True(PanelItemActions.TryCreateOpenFolderStartInfo(item, out ProcessStartInfo? info, out string? error));
            Assert.Null(error);
            Assert.Equal($"\"{directory}\"", info!.Arguments);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void OpenFolder_MissingPathOrNonApp_ReportsError()
    {
        string missingDirectory = Path.Combine(Path.GetTempPath(), "KeyDeckActions_Missing_" + Guid.NewGuid().ToString("N"));
        var missingFile = new ShortcutItem
        {
            Name = "Gone",
            TargetPath = Path.Combine(missingDirectory, "gone.exe"),
        };
        Assert.False(PanelItemActions.TryCreateOpenFolderStartInfo(missingFile, out ProcessStartInfo? info, out string? error));
        Assert.Null(info);
        Assert.Contains("不存在", error);

        var feature = new ShortcutItem { Kind = PanelItemKind.Feature, TargetId = "builtin.settings", Name = "设置" };
        Assert.False(PanelItemActions.TryCreateOpenFolderStartInfo(feature, out _, out string? featureError));
        Assert.Contains("应用程序", featureError);

        var blank = new ShortcutItem { Name = "Blank", TargetPath = "   " };
        Assert.False(PanelItemActions.TryCreateOpenFolderStartInfo(blank, out _, out string? blankError));
        Assert.Contains("文件名", blankError);

        Assert.False(PanelItemActions.TryCreateOpenFolderStartInfo(null, out _, out string? nullError));
        Assert.Contains("无效", nullError);
    }
}
