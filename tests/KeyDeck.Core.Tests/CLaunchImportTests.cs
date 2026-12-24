using System.Text;
using KeyDeck.Core.Configuration;
using Xunit;

namespace KeyDeck.Core.Tests;

public sealed class CLaunchImportTests
{
    static string Lines(params string[] lines) => string.Join("\r\n", lines);

    [Fact]
    public void Parse_PagesAndButtonsBecomeTabsAndItems()
    {
        string ini = Lines(
            "",
            "[General]",
            "Version=04010000",
            "",
            "[Pages]",
            "Count=2",
            "",
            "[Page000]",
            "Name=编程",
            "Count=2",
            "",
            "[Btn000]",
            "Position=3",
            "Type=00000001",
            "Name=Notepad",
            "File=C:\\Windows\\notepad.exe",
            "Parameter=--demo=1&x=2",
            "Directory=C:\\Windows",
            "",
            "[Btn001]",
            "Position=0",
            "Type=00000001",
            "Name=cmd",
            "File=C:\\Windows\\System32\\cmd.exe",
            "Parameter=",
            "Directory=",
            "",
            "[Page001]",
            "Name=工具",
            "Count=1",
            "",
            "[Btn000]",
            "Position=0",
            "Name=这个按钮没有文件名",
            "File=",
            "",
            "[Btn001]",
            "Position=1",
            "Name=Powershell",
            "File=C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe");

        CLaunchImportResult result = CLaunchIniImporter.Parse(ini, @"D:\system\claunch\Data\CLaunch.ini");

        Assert.Equal(2, result.TabCount);
        Assert.Equal(3, result.ItemCount);
        Assert.Equal("CLaunch.ini", result.SourceName);
        Assert.Equal(PanelConfig.DefaultColumns, result.Panel.Columns);
        Assert.Equal(PanelConfig.DefaultRows, result.Panel.Rows);
        Assert.Equal(["编程", "工具"], result.Panel.Tabs.Select(tab => tab.Name));

        ShortcutItem first = result.Panel.Tabs[0].Items[0];
        Assert.Equal("cmd", first.Name);
        Assert.Equal(@"C:\Windows\System32\cmd.exe", first.TargetPath);
        Assert.Null(first.Arguments);
        Assert.Null(first.WorkingDirectory);

        ShortcutItem second = result.Panel.Tabs[0].Items[1];
        Assert.Equal("Notepad", second.Name);
        Assert.Equal(@"C:\Windows\notepad.exe", second.TargetPath);
        Assert.Equal("--demo=1&x=2", second.Arguments);
        Assert.Equal(@"C:\Windows", second.WorkingDirectory);

        Assert.Single(result.Panel.Tabs[1].Items);
        Assert.Equal("Powershell", result.Panel.Tabs[1].Items[0].Name);
        Assert.Single(result.Skipped);
        Assert.Contains("工具/这个按钮没有文件名", result.Skipped[0]);
        Assert.Contains("无目标路径", result.Skipped[0]);
    }

    [Fact]
    public void Parse_UsesViewMode1PosThenPositionAndKeepsUnpositionedLast()
    {
        string ini = Lines(
            "[Page000]",
            "Name=排序",
            "[Btn000]",
            "Name=右下",
            "File=C:\\a.exe",
            "ViewMode1Pos=1,2",
            "[Btn001]",
            "Name=左上",
            "File=C:\\b.exe",
            "ViewMode1Pos=0,0",
            "[Btn002]",
            "Name=无位置A",
            "File=C:\\c.exe",
            "[Btn003]",
            "Name=无位置B",
            "File=C:\\d.exe",
            "[Page001]",
            "Name=旧位置",
            "[Btn000]",
            "Name=第二",
            "File=C:\\e.exe",
            "Position=5",
            "[Btn001]",
            "Name=第一",
            "File=C:\\f.exe",
            "Position=2");

        CLaunchImportResult result = CLaunchIniImporter.Parse(ini);

        Assert.Equal(["左上", "右下", "无位置A", "无位置B"], result.Panel.Tabs[0].Items.Select(item => item.Name));
        Assert.Equal(["第一", "第二"], result.Panel.Tabs[1].Items.Select(item => item.Name));
        Assert.Empty(result.Skipped);
    }

    [Fact]
    public void Parse_SkipsSpecialShellAndSubMenuButtonsButKeepsMissingFilesAndUrls()
    {
        string ini = Lines(
            "[Page000]",
            "Name=系统",
            "[Btn000]",
            "Name=此电脑",
            "File=",
            "[Btn001]",
            "Name=Shell项",
            "File=shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
            "[Btn002]",
            "Name=CLSID",
            "File=::{20D04FE0-3AEA-1069-A2D8-08002B30309D}",
            "[Btn003]",
            "Name=子菜单",
            "File=C:\\a.exe",
            "SubMenuIdx=1",
            "[Btn004]",
            "Name=文档",
            "File=C:\\docs\\readme.txt",
            "[Btn005]",
            "Name=Cpolar",
            "File=C:\\Windows\\Installer\\{6999C327-6148-4692-B189-C9661B8FC004}\\app.ico",
            "[Btn006]",
            "Name=网站",
            "File=https://example.test/path?q=1",
            "[Btn007]",
            "Name=邮箱",
            "File=mailto:test@example.test");

        CLaunchImportResult result = CLaunchIniImporter.Parse(ini, @"C:\CLaunch\Data\CLaunch.ini");

        Assert.Equal(4, result.ItemCount);
        Assert.Equal(["文档", "Cpolar", "网站", "邮箱"], result.Panel.Tabs[0].Items.Select(item => item.Name));
        Assert.Equal(@"C:\docs\readme.txt", result.Panel.Tabs[0].Items[0].TargetPath);
        Assert.EndsWith("app.ico", result.Panel.Tabs[0].Items[1].TargetPath);
        Assert.Equal("https://example.test/path?q=1", result.Panel.Tabs[0].Items[2].TargetPath);
        Assert.Equal("mailto:test@example.test", result.Panel.Tabs[0].Items[3].TargetPath);
        Assert.Equal(4, result.Skipped.Count);
        Assert.Contains(result.Skipped, entry => entry.Contains("此电脑") && entry.Contains("无目标路径"));
        Assert.Contains(result.Skipped, entry => entry.Contains("Shell项") && entry.Contains("Shell"));
        Assert.Contains(result.Skipped, entry => entry.Contains("CLSID") && entry.Contains("Shell"));
        Assert.Contains(result.Skipped, entry => entry.Contains("子菜单") && entry.Contains("子菜单"));
    }

    [Fact]
    public void Parse_ResolvesRelativePathsAgainstCLaunchRootAndExpandsEnvironment()
    {
        string root = Path.Combine(Path.GetTempPath(), "KeyDeckCLaunchTests_" + Guid.NewGuid().ToString("N"));
        string dataDir = Path.Combine(root, "Data");
        Directory.CreateDirectory(dataDir);
        try
        {
            File.WriteAllText(Path.Combine(root, "CLaunch.exe"), string.Empty);
            string iniPath = Path.Combine(dataDir, "CLaunch.ini");

            string ini = Lines(
                "[Page000]",
                "Name=相对路径",
                "[Btn000]",
                "Name=相对程序",
                "File=.\\tools\\app.exe",
                "Directory=.\\tools",
                "[Btn001]",
                "Name=相对目录",
                "File=tools\\other.exe",
                "[Btn002]",
                "Name=环境变量",
                "File=%SystemRoot%\\System32\\notepad.exe",
                "[Btn003]",
                "Name=带引号",
                "File=\"C:\\Program Files\\App\\app.exe\"");

            CLaunchImportResult result = CLaunchIniImporter.Parse(ini, iniPath);

            Assert.Equal(Path.Combine(root, "tools", "app.exe"), result.Panel.Tabs[0].Items[0].TargetPath);
            Assert.Equal(Path.Combine(root, "tools"), result.Panel.Tabs[0].Items[0].WorkingDirectory);
            Assert.Equal(Path.Combine(root, "tools", "other.exe"), result.Panel.Tabs[0].Items[1].TargetPath);
            Assert.Equal(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot")!, "System32", "notepad.exe"),
                result.Panel.Tabs[0].Items[2].TargetPath);
            Assert.Equal(@"C:\Program Files\App\app.exe", result.Panel.Tabs[0].Items[3].TargetPath);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Parse_FallsBackToDataFolderParentWithoutCLaunchExe()
    {
        string root = Path.Combine(Path.GetTempPath(), "KeyDeckCLaunchTests_" + Guid.NewGuid().ToString("N"));
        string dataDir = Path.Combine(root, "Data");
        Directory.CreateDirectory(dataDir);
        try
        {
            string iniPath = Path.Combine(dataDir, "CLaunch.ini");
            string ini = Lines(
                "[Page000]",
                "[Btn000]",
                "File=tools\\app.exe");

            CLaunchImportResult result = CLaunchIniImporter.Parse(ini, iniPath);

            Assert.Equal(Path.Combine(root, "tools", "app.exe"), result.Panel.Tabs[0].Items[0].TargetPath);
            Assert.Equal("app", result.Panel.Tabs[0].Items[0].Name);
            Assert.Equal("分组 1", result.Panel.Tabs[0].Name);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Parse_GrowsGridForLargePagesAndTruncatesOverMaximum()
    {
        var builder = new StringBuilder();
        builder.AppendLine("[Page000]");
        builder.AppendLine("Name=大页");
        for (int i = 0; i < 25; i++)
        {
            builder.AppendLine($"[Btn{i:000}]");
            builder.AppendLine($"Position={i}");
            builder.AppendLine($"Name=App{i}");
            builder.AppendLine($"File=C:\\Apps\\App{i}.exe");
        }

        CLaunchImportResult grown = CLaunchIniImporter.Parse(builder.ToString());
        Assert.Equal(25, grown.ItemCount);
        Assert.Equal(PanelConfig.DefaultColumns, grown.Panel.Columns);
        Assert.Equal(5, grown.Panel.Rows);
        Assert.True(grown.Panel.Capacity >= 25);
        Assert.Empty(grown.Skipped);

        var huge = new StringBuilder();
        huge.AppendLine("[Page000]");
        huge.AppendLine("Name=超大页");
        for (int i = 0; i < 60; i++)
        {
            huge.AppendLine($"[Btn{i:000}]");
            huge.AppendLine($"Position={i}");
            huge.AppendLine($"Name=App{i}");
            huge.AppendLine($"File=C:\\Apps\\App{i}.exe");
        }

        CLaunchImportResult truncated = CLaunchIniImporter.Parse(huge.ToString());
        Assert.Equal(PanelConfig.MaxColumns, truncated.Panel.Columns);
        Assert.Equal(PanelConfig.MaxRows, truncated.Panel.Rows);
        Assert.Equal(PanelConfig.MaxColumns * PanelConfig.MaxRows, truncated.ItemCount);
        Assert.Single(truncated.Skipped);
        Assert.Contains("超出网格", truncated.Skipped[0]);
    }

    [Fact]
    public void ImportFile_DecodesUtf16WithBomAndIgnoresSubMenuSections()
    {
        string path = Path.Combine(Path.GetTempPath(), "KeyDeckCLaunch_" + Guid.NewGuid().ToString("N") + ".ini");
        try
        {
            string ini = Lines(
                "[General]",
                "Version=04010000",
                "[SubMenu]",
                "Rows=3",
                "Columns=8",
                "[Pages]",
                "Count=1",
                "[Page000]",
                "Name=编程",
                "Count=1",
                "[Btn000]",
                "Position=0",
                "Name=记事本",
                "File=C:\\Windows\\notepad.exe",
                "[SubMenu000]",
                "[Btn000]",
                "Name=子菜单按钮",
                "File=C:\\hidden.exe");
            File.WriteAllText(path, ini, Encoding.Unicode);

            CLaunchImportResult result = CLaunchIniImporter.ImportFile(path);

            Assert.Equal("编程", result.Panel.Tabs[0].Name);
            Assert.Equal("记事本", result.Panel.Tabs[0].Items[0].Name);
            Assert.Single(result.Panel.Tabs[0].Items);
            Assert.Empty(result.Skipped);
            Assert.Contains("已从 " + Path.GetFileName(path) + " 导入 1 个分组、1 个格子", result.Summary);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void ImportFile_ThrowsForMissingOrInvalidInput()
    {
        Assert.Throws<ArgumentException>(() => CLaunchIniImporter.ImportFile("   "));
        Assert.Throws<FileNotFoundException>(() => CLaunchIniImporter.ImportFile(Path.Combine(Path.GetTempPath(), "KeyDeckMissing_" + Guid.NewGuid().ToString("N") + ".ini")));
        Assert.Throws<InvalidDataException>(() => CLaunchIniImporter.Parse("[General]\r\nVersion=1\r\n"));
    }

    [Fact]
    public void Summary_ReportsSkippedItems()
    {
        string ini = Lines(
            "[Page000]",
            "Name=编程",
            "[Btn000]",
            "Name=此电脑",
            "File=",
            "[Btn001]",
            "Name=记事本",
            "File=C:\\Windows\\notepad.exe");

        CLaunchImportResult result = CLaunchIniImporter.Parse(ini, @"D:\system\claunch\Data\CLaunch.ini");

        Assert.Contains("1 个分组、1 个格子", result.Summary);
        Assert.Contains("跳过 1 项", result.Summary);
        Assert.Contains("编程/此电脑", result.Summary);
        Assert.Contains("已覆盖当前面板", result.Summary);
    }
}
