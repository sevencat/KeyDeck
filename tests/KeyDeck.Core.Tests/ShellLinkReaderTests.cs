using KeyDeck.Core.Apps;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class ShellLinkReaderTests
{
    [Fact]
    public void Parse_ReadsLinkInfoStringDataAndIconIndex()
    {
        byte[] data = ShellLinkTestBuilder.Build(
            localBasePath: @"C:\Program Files\My App\",
            commonPathSuffix: "MyApp.exe",
            includeIdList: true,
            description: "My App shortcut",
            relativePath: @"..\MyApp.exe",
            workingDirectory: @"C:\Program Files\My App",
            arguments: "--profile \"work\"",
            iconLocation: @"C:\Program Files\My App\MyApp.exe",
            iconIndex: 3);

        ShellLinkInfo info = ShellLinkReader.Parse(data);

        Assert.Equal(@"C:\Program Files\My App\MyApp.exe", info.TargetPath);
        Assert.Equal("My App shortcut", info.Description);
        Assert.Equal(@"..\MyApp.exe", info.RelativePath);
        Assert.Equal(@"C:\Program Files\My App", info.WorkingDirectory);
        Assert.Equal("--profile \"work\"", info.Arguments);
        Assert.Equal(@"C:\Program Files\My App\MyApp.exe", info.IconLocation);
        Assert.Equal(3, info.IconIndex);
    }

    [Fact]
    public void Parse_CombinesLocalBasePathAndSuffixWithSeparatorWhenMissing()
    {
        byte[] data = ShellLinkTestBuilder.Build(
            localBasePath: @"C:\Tools\Editor",
            commonPathSuffix: "editor.exe");

        ShellLinkInfo info = ShellLinkReader.Parse(data);

        Assert.Equal(@"C:\Tools\Editor\editor.exe", info.TargetPath);
    }

    [Fact]
    public void Parse_PrefersUnicodeLinkInfoStrings()
    {
        byte[] data = ShellLinkTestBuilder.Build(
            localBasePath: @"C:\Fallback\",
            commonPathSuffix: "fallback.exe",
            localBasePathUnicode: @"C:\应用\工具\",
            commonPathSuffixUnicode: "工具.exe");

        ShellLinkInfo info = ShellLinkReader.Parse(data);

        Assert.Equal(@"C:\应用\工具\工具.exe", info.TargetPath);
    }

    [Fact]
    public void Parse_ReadsNetworkPath()
    {
        byte[] data = ShellLinkTestBuilder.Build(networkPath: @"\\server\share\tools\app.exe");

        ShellLinkInfo info = ShellLinkReader.Parse(data);

        Assert.Equal(@"\\server\share\tools\app.exe", info.TargetPath);
    }

    [Fact]
    public void Parse_PrefersUnicodeNetworkPath()
    {
        byte[] data = ShellLinkTestBuilder.Build(
            networkPath: @"\\server\share\ansi.exe",
            networkPathUnicode: @"\\服务器\共享\工具.exe");

        ShellLinkInfo info = ShellLinkReader.Parse(data);

        Assert.Equal(@"\\服务器\共享\工具.exe", info.TargetPath);
    }

    [Fact]
    public void Parse_UsesEnvironmentVariableBlockWhenLinkInfoIsAbsent()
    {
        byte[] data = ShellLinkTestBuilder.Build(
            environmentTarget: @"%SystemRoot%\System32\notepad.exe",
            arguments: "/a");

        ShellLinkInfo info = ShellLinkReader.Parse(data);

        Assert.Equal(@"%SystemRoot%\System32\notepad.exe", info.TargetPath);
        Assert.Equal("/a", info.Arguments);
    }

    [Fact]
    public void TryRead_ReadsFromFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"keydeck-{Guid.NewGuid():N}.lnk");
        try
        {
            byte[] data = ShellLinkTestBuilder.Build(
                localBasePath: @"C:\Windows\System32\notepad.exe",
                arguments: "readme.txt");
            File.WriteAllBytes(path, data);

            Assert.True(ShellLinkReader.TryRead(path, out ShellLinkInfo? info));
            Assert.NotNull(info);
            Assert.Equal(@"C:\Windows\System32\notepad.exe", info!.TargetPath);
            Assert.Equal("readme.txt", info.Arguments);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryRead_ReturnsFalseForMissingFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"keydeck-missing-{Guid.NewGuid():N}.lnk");
        Assert.False(ShellLinkReader.TryRead(path, out _));
    }

    [Fact]
    public void TryParse_RejectsInvalidOrTruncatedData()
    {
        Assert.False(ShellLinkReader.TryParse(new byte[10], out _));

        byte[] valid = ShellLinkTestBuilder.Build(localBasePath: @"C:\demo.exe");
        Assert.False(ShellLinkReader.TryParse(valid[..^3], out _));

        byte[] badHeaderSize = (byte[])valid.Clone();
        badHeaderSize[0] = 0x4B;
        Assert.False(ShellLinkReader.TryParse(badHeaderSize, out _));

        byte[] badClsid = (byte[])valid.Clone();
        badClsid[4] ^= 0xFF;
        Assert.False(ShellLinkReader.TryParse(badClsid, out _));
    }

    [Fact]
    public void Parse_ThrowsOnTruncatedStringData()
    {
        byte[] data = ShellLinkTestBuilder.Build(arguments: "some long arguments");
        byte[] truncated = data[..^5];

        Assert.False(ShellLinkReader.TryParse(truncated, out _));
        Assert.Throws<InvalidDataException>(() => ShellLinkReader.Parse(truncated));
    }
}
