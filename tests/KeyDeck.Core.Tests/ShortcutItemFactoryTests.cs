using KeyDeck.Core.Configuration;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class ShortcutItemFactoryTests : IDisposable
{
    readonly string _directory;

    public ShortcutItemFactoryTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"keydeck-shortcut-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void TryCreateFromPath_Directory_UsesFolderName()
    {
        string folder = Path.Combine(_directory, "MyTools");
        Directory.CreateDirectory(folder);

        bool ok = ShortcutItemFactory.TryCreateFromPath(folder, out ShortcutItem? item);

        Assert.True(ok);
        Assert.NotNull(item);
        Assert.Equal("MyTools", item!.Name);
        Assert.Equal(folder, item.TargetPath);
        Assert.Null(item.Arguments);
    }

    [Fact]
    public void TryCreateFromPath_File_StripsExtensionAndExpandsFullPath()
    {
        string file = Path.Combine(_directory, "notes.txt");
        File.WriteAllText(file, "x");

        bool ok = ShortcutItemFactory.TryCreateFromPath(file, out ShortcutItem? item);

        Assert.True(ok);
        Assert.Equal("notes", item!.Name);
        Assert.Equal(file, item.TargetPath);
    }

    [Fact]
    public void TryCreateFromPath_MissingOrBlank_ReturnsFalse()
    {
        Assert.False(ShortcutItemFactory.TryCreateFromPath(null, out _));
        Assert.False(ShortcutItemFactory.TryCreateFromPath("   ", out _));
        Assert.False(ShortcutItemFactory.TryCreateFromPath(Path.Combine(_directory, "missing.exe"), out _));
    }

    [Fact]
    public void TryCreateFromPath_Shortcut_ResolvesTargetArgumentsAndWorkingDirectory()
    {
        string target = Path.Combine(_directory, "demo.exe");
        File.WriteAllText(target, string.Empty);
        string working = Path.Combine(_directory, "work");
        Directory.CreateDirectory(working);
        string lnk = Path.Combine(_directory, "Demo App.lnk");
        File.WriteAllBytes(lnk, ShellLinkTestBuilder.Build(
            localBasePath: target,
            arguments: "--profile work",
            workingDirectory: working,
            description: "Demo"));

        bool ok = ShortcutItemFactory.TryCreateFromPath(lnk, out ShortcutItem? item);

        Assert.True(ok);
        Assert.Equal("Demo App", item!.Name);
        Assert.Equal(target, item.TargetPath);
        Assert.Equal("--profile work", item.Arguments);
        Assert.Equal(working, item.WorkingDirectory);
    }

    [Fact]
    public void TryCreateFromPath_UnresolvedShortcut_KeepsShortcutPath()
    {
        string lnk = Path.Combine(_directory, "Broken.lnk");
        File.WriteAllBytes(lnk, ShellLinkTestBuilder.Build(
            localBasePath: Path.Combine(_directory, "does-not-exist.exe"),
            arguments: "--ignored",
            workingDirectory: _directory));

        bool ok = ShortcutItemFactory.TryCreateFromPath(lnk, out ShortcutItem? item);

        Assert.True(ok);
        Assert.Equal("Broken", item!.Name);
        Assert.Equal(lnk, item.TargetPath);
        Assert.Null(item.Arguments);
    }
}
