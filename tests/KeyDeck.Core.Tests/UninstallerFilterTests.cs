using KeyDeck.Core.Apps;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class UninstallerFilterTests
{
    [Theory]
    [InlineData("uninst.exe", true)]
    [InlineData("unins000.exe", true)]
    [InlineData("uninst000.exe", true)]
    [InlineData("uninstall.exe", true)]
    [InlineData("UNINST.EXE", true)]
    [InlineData(@"C:\Program Files\Demo\unins000.exe", true)]
    [InlineData("Uninstall Demo.exe", true)]
    [InlineData("卸载 Demo.exe", true)]
    [InlineData("卸載 Demo.exe", true)]
    [InlineData("アンインストール Demo.exe", true)]
    [InlineData(@"C:\Start Menu\Uninstall Demo.lnk", true)]
    [InlineData("卸载 Demo.lnk", true)]
    [InlineData("Désinstaller Demo.exe", true)]
    [InlineData("install.exe", false)]
    [InlineData("Demo.exe", false)]
    [InlineData("Uninstaller.txt", false)]
    [InlineData("NotUninstall.exe", false)]
    [InlineData("卸载说明.txt", false)]
    [InlineData("uninst.lnk", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsUninstaller_MatchesFlowLauncherNamingRules(string? name, bool expected)
    {
        Assert.Equal(expected, UninstallerFilter.IsUninstaller(name));
    }
}
