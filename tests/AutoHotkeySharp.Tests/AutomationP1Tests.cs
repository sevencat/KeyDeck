using System.Diagnostics;
using System.Text;
using AHK;
using Xunit;

namespace AutoHotkeySharp.Tests;

public sealed class AutomationP1Tests
{
    // ---------- Files / directories ----------

    [Fact]
    public void FileInfoFunctions_ReportSizeTimeAndAttributes()
    {
        string directory = CreateTempDirectory();
        try
        {
            string file = Path.Combine(directory, "sample.txt");
            File.WriteAllText(file, new string('x', 2048));
            var timestamp = new DateTime(2024, 12, 24, 8, 30, 5, DateTimeKind.Local);
            File.SetLastWriteTime(file, timestamp);
            Directory.CreateDirectory(Path.Combine(directory, "nested"));
            var options = new ScriptOptions { WorkingDir = directory };

            string info = ScriptTest.RunString("""
                size := FileGetSize("sample.txt")
                sizeK := FileGetSize("sample.txt", "K")
                stamp := FileGetTime("sample.txt", "M")
                formatted := FileGetTime("sample.txt", "M", "yyyy-MM-dd HH:mm:ss")
                unix := FileGetTime("sample.txt", "M", "Seconds") > 1000000000 ? 1 : 0
                return size . "|" . sizeK . "|" . stamp . "|" . formatted . "|" . unix
                """, options);

            Assert.Equal("2048|2|20241224083005|2024-12-24 08:30:05|1", info);

            string updated = ScriptTest.RunString("""
                FileSetTime("20250102030405", "sample.txt")
                after := FileGetTime("sample.txt", "M")
                created := FileSetTime("20250102030405", "sample.txt", "C")
                createdStamp := FileGetTime("sample.txt", "C")
                return after . "|" . createdStamp
                """, options);
            Assert.Equal("20250102030405|20250102030405", updated);

            string attributes = ScriptTest.RunString("""
                FileSetAttributes("+R +H", "sample.txt")
                first := FileGetAttributes("sample.txt")
                hasR := InStr(first, "R") > 0 ? 1 : 0
                hasH := InStr(first, "H") > 0 ? 1 : 0
                FileSetAttributes("-R -H", "sample.txt")
                second := FileGetAttributes("sample.txt")
                cleared := InStr(second, "R") + InStr(second, "H")
                return hasR . "|" . hasH . "|" . cleared . "|" . DirExist("nested") . "|" . DirExist("missing") . "|" . FileGetAttributes("nested") . "|" . FileGetAttributes("missing")
                """, options);
            Assert.Equal("1|1|0|D||D|", attributes);

            Assert.Throws<AhkException>(() => ScriptTest.Run("FileGetSize(\"missing.txt\")", options));
            Assert.Throws<AhkException>(() => ScriptTest.Run("FileGetTime(\"missing.txt\")", options));
            Assert.Throws<AhkException>(() => ScriptTest.Run("FileSetTime(\"20250102030405\", \"missing.txt\")", options));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DirCopyAndDirMove_WorkWithOverwriteAndIntoFolderOptions()
    {
        string directory = CreateTempDirectory();
        try
        {
            string source = Path.Combine(directory, "src");
            Directory.CreateDirectory(Path.Combine(source, "sub"));
            File.WriteAllText(Path.Combine(source, "root.txt"), "root");
            File.WriteAllText(Path.Combine(source, "sub", "child.txt"), "child");
            var options = new ScriptOptions { WorkingDir = directory };

            ScriptTest.Run("DirCopy(\"src\", \"copy\")", options);
            Assert.Equal("child", File.ReadAllText(Path.Combine(directory, "copy", "sub", "child.txt")));
            Assert.Throws<AhkException>(() => ScriptTest.Run("DirCopy(\"src\", \"copy\")", options));
            ScriptTest.Run("DirCopy(\"src\", \"copy\", 1)", options);

            File.WriteAllText(Path.Combine(source, "root.txt"), "changed");
            ScriptTest.Run("DirCopy(\"src\", \"copy\", 1)", options);
            Assert.Equal("changed", File.ReadAllText(Path.Combine(directory, "copy", "root.txt")));

            ScriptTest.Run("DirMove(\"copy\", \"moved\")", options);
            Assert.False(Directory.Exists(Path.Combine(directory, "copy")));
            Assert.True(Directory.Exists(Path.Combine(directory, "moved")));

            Directory.CreateDirectory(Path.Combine(directory, "target"));
            File.WriteAllText(Path.Combine(directory, "target", "stale.txt"), "stale");
            Assert.Throws<AhkException>(() => ScriptTest.Run("DirMove(\"moved\", \"target\")", options));
            ScriptTest.Run("DirMove(\"moved\", \"target\", 1)", options);
            Assert.True(File.Exists(Path.Combine(directory, "target", "root.txt")));
            Assert.False(File.Exists(Path.Combine(directory, "target", "stale.txt")));

            Directory.CreateDirectory(Path.Combine(directory, "parent"));
            ScriptTest.Run("DirMove(\"target\", \"parent\", 2)", options);
            Assert.True(File.Exists(Path.Combine(directory, "parent", "target", "root.txt")));
            Assert.False(Directory.Exists(Path.Combine(directory, "target")));

            Assert.Throws<AhkException>(() => ScriptTest.Run("DirMove(\"missing\", \"anywhere\")", options));
            Assert.Throws<AhkException>(() => ScriptTest.Run("DirCopy(\"missing\", \"anywhere\")", options));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FileAndDirSelect_UseUiHost()
    {
        var ui = new P1UiHost
        {
            FileResult = ["C:\\picked\\a.txt", "C:\\picked\\b.txt"],
            FolderResult = "C:\\picked\\folder",
        };
        var options = new ScriptOptions { Ui = ui };

        string source = """
            one := FileSelect("", "C:\root", "Pick files", "Text (*.txt)")
            firstMultiple := FileSelect("M", "C:\root", "Pick many")
            secondMultiple := FileSelect("M")
            saved := FileSelect("S", "", "Save file")
            folder := DirSelect("", "C:\root", "Pick folder")
            viaFileSelect := FileSelect("D", "C:\root", "Pick folder 2")
            return one . "|" . firstMultiple[1] . "|" . firstMultiple[2] . "|" . secondMultiple[2] . "|" . saved . "|" . folder . "|" . viaFileSelect
            """;

        string result = ScriptTest.RunString(source, options);
        Assert.Equal("C:\\picked\\a.txt|C:\\picked\\a.txt|C:\\picked\\b.txt|C:\\picked\\b.txt|C:\\picked\\a.txt|C:\\picked\\folder|C:\\picked\\folder", result);

        Assert.Equal(4, ui.FileRequests.Count);
        ScriptFileSelectRequest single = ui.FileRequests[0];
        Assert.Equal("Pick files", single.Title);
        Assert.Equal("Text (*.txt)", single.Filter);
        Assert.Equal("C:\\root", single.DefaultDirectory);
        Assert.False(single.Multiple);
        Assert.False(single.Save);
        Assert.True(ui.FileRequests[1].Multiple);
        Assert.False(ui.FileRequests[1].Save);
        Assert.True(ui.FileRequests[2].Multiple);
        Assert.True(ui.FileRequests[3].Save);
        Assert.Equal("Save file", ui.FileRequests[3].Title);

        Assert.Equal(2, ui.FolderRequests.Count);
        Assert.Equal("Pick folder", ui.FolderRequests[0].Title);
        Assert.Equal("C:\\root", ui.FolderRequests[0].DefaultDirectory);
        Assert.Equal("Pick folder 2", ui.FolderRequests[1].Title);

        // Without a UI host the pickers return empty results.
        Assert.Equal(string.Empty, ScriptTest.RunString("return FileSelect()"));
        Assert.Equal(string.Empty, ScriptTest.RunString("return DirSelect()"));
    }

    // ---------- Registry ----------

    [Fact]
    public void RegistryFunctions_RoundTripCommonValueTypes()
    {
        string subKey = "Software\\KeyDeckAhkTests_" + Guid.NewGuid().ToString("N");
        string key = "HKCU\\" + subKey;
        string? previousEnv = Environment.GetEnvironmentVariable("KEYDECK_AHK_REG_EXPAND");
        Environment.SetEnvironmentVariable("KEYDECK_AHK_REG_EXPAND", "expanded-value");
        try
        {
            string source = $$"""
                RegCreateKey("{{key}}")
                RegWrite("hello", "REG_SZ", "{{key}}", "Text")
                RegWrite("default-text", "REG_SZ", "{{key}}")
                RegWrite(42, "REG_DWORD", "{{key}}", "Count")
                RegWrite(1234567890123, "REG_QWORD", "{{key}}", "Big")
                RegWrite("0102FF", "REG_BINARY", "{{key}}", "Bytes")
                RegWrite(["one", "two"], "REG_MULTI_SZ", "{{key}}", "Multi")
                RegWrite("%KEYDECK_AHK_REG_EXPAND%", "REG_EXPAND_SZ", "{{key}}", "Expand")
                RegWrite("x", "REG_SZ", "{{key}}", "Pipe")
                RegDelete("{{key}}", "Pipe")
                text := RegRead("{{key}}", "Text")
                def := RegRead("{{key}}")
                count := RegRead("{{key}}", "Count")
                big := RegRead("{{key}}", "Big")
                bytes := RegRead("{{key}}", "Bytes")
                multi := RegRead("{{key}}", "Multi")
                expand := RegRead("{{key}}", "Expand")
                missing := RegRead("{{key}}", "Missing", "fallback")
                pipeGone := RegRead("{{key}}", "Pipe", "gone")
                return text . "|" . def . "|" . count . "|" . big . "|" . bytes . "|" . multi[1] . "|" . multi[2] . "|" . expand . "|" . missing . "|" . pipeGone
                """;

            string result = ScriptTest.RunString(source);
            Assert.Equal("hello|default-text|42|1234567890123|0102FF|one|two|expanded-value|fallback|gone", result);

            Assert.Throws<AhkException>(() => ScriptTest.Run("RegRead(\"" + key + "\", \"Missing\")"));
            Assert.Throws<AhkException>(() => ScriptTest.Run("RegDelete(\"" + key + "\", \"Missing\")"));

            string deleted = ScriptTest.RunString($$"""
                RegDeleteKey("{{key}}")
                return RegRead("{{key}}", "Text", "gone")
                """);
            Assert.Equal("gone", deleted);
        }
        finally
        {
            try
            {
                ScriptTest.Run("RegDeleteKey(\"" + key + "\")");
            }
            catch (AhkException)
            {
            }
            Environment.SetEnvironmentVariable("KEYDECK_AHK_REG_EXPAND", previousEnv);
        }
    }

    // ---------- Process ----------

    [Fact]
    public void ProcessFunctions_FindWaitAndCloseProcess()
    {
        long pid = Environment.ProcessId;
        using Process current = Process.GetProcessById((int)pid);
        string processName = current.ProcessName;

        string self = ScriptTest.RunString($$"""
            omitted := ProcessExist()
            byNumber := ProcessExist({{pid}})
            byString := ProcessExist("{{pid}}")
            byName := ProcessExist("{{processName}}") > 0 ? 1 : 0
            return omitted . "|" . byNumber . "|" . byString . "|" . byName
            """);
        Assert.Equal($"{pid}|{pid}|{pid}|1", self);

        var startInfo = new ProcessStartInfo
        {
            FileName = "ping.exe",
            Arguments = "-n 30 127.0.0.1",
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
        };
        using Process? child = Process.Start(startInfo);
        Assert.NotNull(child);
        int childPid = child!.Id;
        try
        {
            string nonce = Guid.NewGuid().ToString("N");
            string source = $$"""
                waited := ProcessWait({{childPid}}, 2)
                running := ProcessExist({{childPid}})
                stillRunning := ProcessWaitClose({{childPid}}, 0.05)
                closed := ProcessClose({{childPid}})
                gone := ProcessExist({{childPid}})
                afterClose := ProcessWaitClose({{childPid}}, 0.05)
                missing := ProcessExist("KeyDeckNoSuchProcess_{{nonce}}")
                waitMissing := ProcessWait("KeyDeckNoSuchProcess_{{nonce}}", 0.05)
                closeMissing := ProcessClose("KeyDeckNoSuchProcess_{{nonce}}")
                return waited . "|" . running . "|" . stillRunning . "|" . closed . "|" . gone . "|" . afterClose . "|" . missing . "|" . waitMissing . "|" . closeMissing
                """;

            string result = ScriptTest.RunString(source);
            Assert.Equal($"{childPid}|{childPid}|0|{childPid}|0|0|0|0|0", result);
            Assert.True(child.WaitForExit(3000));
        }
        finally
        {
            try
            {
                if (!child.HasExited)
                    child.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }
            catch (System.ComponentModel.Win32Exception)
            {
            }
        }
    }

    // ---------- Controls ----------

    [Fact]
    public void ControlFunctions_ReadWriteAndPositionControls()
    {
        string title = "KeyDeckAhkControl_" + Guid.NewGuid().ToString("N");
        IntPtr parent = TestWindow.Create(title);
        Assert.NotEqual(IntPtr.Zero, parent);
        long parentId = parent.ToInt64();
        IntPtr edit = TestWindow.CreateChild(parent, "EDIT", "initial", 10, 20, 100, 24);
        IntPtr button = TestWindow.CreateChild(parent, "BUTTON", "Press", 120, 20, 80, 24);
        Assert.NotEqual(IntPtr.Zero, edit);
        Assert.NotEqual(IntPtr.Zero, button);

        try
        {
            string source = $$"""
                win := "ahk_id " . {{parentId}}
                before := ControlGetText("Edit1", win)
                ControlSetText("updated", "Edit1", win)
                after := ControlGetText("Edit1", win)
                pos := ControlGetPos("Edit1", win)
                ControlClick("Button1", win)
                byHwnd := ControlGetText("ahk_id " . {{edit.ToInt64()}}, win)
                return before . "|" . after . "|" . pos[1] . "|" . pos[2] . "|" . pos[3] . "|" . pos[4] . "|" . byHwnd
                """;

            string result = ScriptTest.RunString(source);
            Assert.Equal("initial|updated|10|20|100|24|updated", result);
            Assert.Throws<AhkException>(() => ScriptTest.Run("ControlGetText(\"Edit9\", \"ahk_id \" . " + parentId + ")"));
            Assert.Throws<AhkException>(() => ScriptTest.Run("ControlGetText(\"Edit1\", \"KeyDeckMissingWindow_" + Guid.NewGuid().ToString("N") + "\")"));
        }
        finally
        {
            if (TestWindow.IsWindow(parent))
                TestWindow.DestroyWindow(parent);
        }
    }

    // ---------- Input / clipboard / dialogs ----------

    [Fact]
    public void InputFunctions_ForwardToHostAndStoreDelays()
    {
        var input = new RecordingInputHost();
        var ui = new P1UiHost();
        var options = new ScriptOptions { Input = input, Ui = ui };

        string result = ScriptTest.RunString("""
            prevKey := SetKeyDelay(20, 5)
            prevKey2 := SetKeyDelay(35)
            prevMouse := SetMouseDelay(15)
            SendInput("^a")
            SendPlay("x")
            MouseClickDrag("Right", 10, 20, 30, 40, 0, "R")
            TrayTip("notice", "Title", "", 2)
            ToolTip("")
            beep := SoundBeep(440, 10)
            return prevKey . "|" . prevKey2 . "|" . prevMouse . "|" . beep
            """, options);

        Assert.Equal("10|20|10|", result);
        Assert.Equal(
            [
                "Send:^a",
                "Send:x",
                "Drag:Right:10:20:30:40:0:True",
            ],
            input.Calls);

        Assert.Equal(2, ui.ToolTips.Count);
        Assert.Equal("Title\nnotice", ui.ToolTips[0].Text);
        Assert.Equal(2000, ui.ToolTips[0].DurationMs);
        Assert.Equal(string.Empty, ui.ToolTips[1].Text);
    }

    [Fact]
    public void ToolTip_EmptyTextIsRecordedAsCleanup()
    {
        var ui = new P1UiHost();
        var options = new ScriptOptions { Ui = ui };
        string result = ScriptTest.RunString("""
            ToolTip("visible", 1, 2, 3)
            ToolTip()
            return "ok"
            """, options);
        Assert.Equal("ok", result);
        Assert.Equal(string.Empty, ui.LastToolTip!.Text);
        Assert.Equal(0, ui.LastToolTip.Id);
    }

    [Fact]
    public void ClipWait_ReturnsWhenClipboardHasTextAndTimesOutWhenEmpty()
    {
        string previous = ScriptTest.RunString("return A_Clipboard");
        try
        {
            string result = ScriptTest.RunString("""
                A_Clipboard := "clip-value"
                first := ClipWait(1)
                A_Clipboard := ""
                second := ClipWait(0.05)
                return first . "|" . second
                """);
            Assert.Equal("1|0", result);
        }
        finally
        {
            ScriptTest.Run("A_Clipboard := " + ToAhkStringLiteral(previous));
        }
    }

    [Fact]
    public void InputBox_ReturnsResultObjectWithValueAndCancelWithoutHost()
    {
        var ui = new P1UiHost { InputResult = "typed-value" };
        var options = new ScriptOptions { Ui = ui };
        string result = ScriptTest.RunString(
            "return InputBox(\"Prompt\", \"Title\", \"Password\", \"dflt\").Result . \"|\" . InputBox(\"Prompt\", \"Title\", \"Password\", \"dflt\").Value",
            options);
        Assert.Equal("OK|typed-value", result);
        Assert.NotNull(ui.LastInputBox);
        Assert.Equal("Prompt", ui.LastInputBox!.Prompt);
        Assert.Equal("Title", ui.LastInputBox.Title);
        Assert.Equal("Password", ui.LastInputBox.Options);
        Assert.Equal("dflt", ui.LastInputBox.DefaultValue);

        var cancelled = new P1UiHost { InputResult = null };
        string cancelResult = ScriptTest.RunString(
            "return InputBox(\"Prompt\").Result . \"|\" . InputBox(\"Prompt\").Value",
            new ScriptOptions { Ui = cancelled });
        Assert.Equal("Cancel|", cancelResult);

        string noHost = ScriptTest.RunString("return InputBox(\"Prompt\").Result . \"|\" . InputBox(\"Prompt\").Value");
        Assert.Equal("Cancel|", noHost);
    }

    // ---------- Pure functions: regex / string / math / time ----------

    [Fact]
    public void RegexAndStringFunctions_WorkOnPureStrings()
    {
        string result = ScriptTest.RunString("""
            pos := RegExMatch("Hello World", "i)world")
            missing := RegExMatch("abc", "z")
            replaced := RegExReplace("a1b22c333", "\d+", "#")
            limited := RegExReplace("aaaa", "a", "b", "", 2)
            groups := RegExReplace("John Smith", "(\w+) (\w+)", "$2, $1")
            parts := StrSplit(" one, two ,three ", ",", " ")
            chars := StrSplit("abc")
            cmpIgnore := StrCompare("abc", "ABC")
            cmpExact := StrCompare("abc", "ABC", 1)
            return pos . "|" . missing . "|" . replaced . "|" . limited . "|" . groups . "|" . parts[1] . "|" . parts[2] . "|" . parts[3] . "|" . chars[2] . "|" . cmpIgnore . "|" . cmpExact
            """);

        Assert.Equal("7|0|a#b#c#|bbaa|Smith, John|one|two|three|b|0|1", result);

        string classification = ScriptTest.RunString("""
            return IsDigit("123") . "|" . IsDigit("12a") . "|" . IsAlpha("abc") . "|" . IsAlnum("a1") . "|" . IsUpper("ABC") . "|" . IsLower("abc") . "|" . IsXDigit("1aF") . "|" . IsInteger("42") . "|" . IsInteger(1.5) . "|" . IsFloat("1.5") . "|" . IsFloat(1.5)
            """);
        Assert.Equal("1|0|1|1|1|1|1|1|0|1|1", classification);

        Assert.Throws<AhkException>(() => ScriptTest.Run("RegExMatch(\"abc\", \"(\")"));
    }

    [Fact]
    public void MathFunctions_ComputeExpectedValues()
    {
        Assert.Equal(0d, ScriptTest.RunDouble("return Sin(0)"), 10);
        Assert.Equal(1d, ScriptTest.RunDouble("return Cos(0)"), 10);
        Assert.Equal(0d, ScriptTest.RunDouble("return Tan(0)"), 10);
        Assert.Equal(Math.PI / 2, ScriptTest.RunDouble("return ASin(1)"), 10);
        Assert.Equal(0d, ScriptTest.RunDouble("return ACos(1)"), 10);
        Assert.Equal(Math.PI / 4, ScriptTest.RunDouble("return ATan(1)"), 10);
        Assert.Equal(Math.PI / 2, ScriptTest.RunDouble("return ATan2(1, 0)"), 10);
        Assert.Equal(2d, ScriptTest.RunDouble("return Log(100)"), 10);
        Assert.Equal(1d, ScriptTest.RunDouble("return Ln(Exp(1))"), 6);
        Assert.Equal(8d, ScriptTest.RunDouble("return Pow(2, 3)"), 10);
        Assert.Equal(1L, ScriptTest.RunInt("return IsNaN(Sqrt(-1))"));
        Assert.Equal(0L, ScriptTest.RunInt("return IsNaN(1)"));
    }

    [Fact]
    public void TimeFunctions_FormatAddAndDiffTimestamps()
    {
        string result = ScriptTest.RunString("""
            formatted := FormatTime("20241224083005", "yyyy-MM-dd HH:mm:ss")
            upper := FormatTime("20241224083005", "YYYY/MM/dd")
            addedDays := DateAdd("20241224083005", "Days", 2)
            addedHours := DateAdd("20241224083005", "Hours", 3)
            diffDays := DateDiff("20241226083005", "20241224083005", "Days")
            diffHours := DateDiff("20241224083005", "20241223183005", "Hours")
            diffMonths := DateDiff("20250324083005", "20241224083005", "Months")
            return formatted . "|" . upper . "|" . addedDays . "|" . addedHours . "|" . diffDays . "|" . diffHours . "|" . diffMonths
            """);

        Assert.Equal("2024-12-24 08:30:05|2024/12/24|20241226083005|20241224113005|2|14|3", result);
        Assert.Throws<AhkException>(() => ScriptTest.Run("FormatTime(\"not-a-timestamp\", \"yyyy\")"));
        Assert.Throws<AhkException>(() => ScriptTest.Run("DateAdd(\"20241224083005\", \"Fortnights\", 1)"));
    }

    // ---------- Helpers / fakes ----------

    static string CreateTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "KeyDeckAhkP1Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    static string ToAhkStringLiteral(string value)
    {
        var builder = new StringBuilder("\"");
        foreach (char ch in value)
        {
            switch (ch)
            {
                case '`':
                    builder.Append("``");
                    break;
                case '"':
                    builder.Append("`\"");
                    break;
                case '\n':
                    builder.Append("`n");
                    break;
                case '\r':
                    builder.Append("`r");
                    break;
                case '\t':
                    builder.Append("`t");
                    break;
                default:
                    builder.Append(ch);
                    break;
            }
        }
        builder.Append('"');
        return builder.ToString();
    }

    sealed class RecordingInputHost : IScriptInputHost
    {
        public List<string> Calls { get; } = new();

        public void SendText(string text) => Calls.Add($"SendText:{text}");

        public void Send(string keys) => Calls.Add($"Send:{keys}");

        public void Click(string button, long? x, long? y, int count) =>
            Calls.Add($"Click:{button}:{x}:{y}:{count}");

        public void MouseMove(long x, long y, int speedMs, bool relative) =>
            Calls.Add($"MouseMove:{x}:{y}:{speedMs}:{relative}");

        public void SetCoordMode(string targetType, string relativeTo) =>
            Calls.Add($"CoordMode:{targetType}:{relativeTo}");

        public void MouseClickDrag(string button, long x1, long y1, long x2, long y2, int speedMs, bool relative) =>
            Calls.Add($"Drag:{button}:{x1}:{y1}:{x2}:{y2}:{speedMs}:{relative}");
    }

    sealed class P1UiHost : IScriptUiHost
    {
        public IReadOnlyList<string> FileResult { get; set; } = [];

        public string? FolderResult { get; set; }

        public string? InputResult { get; set; }

        public ScriptFileSelectRequest? LastFileSelect { get; private set; }

        public ScriptFolderSelectRequest? LastFolderSelect { get; private set; }

        public ScriptInputBoxRequest? LastInputBox { get; private set; }

        public ScriptToolTipRequest? LastToolTip { get; private set; }

        public List<ScriptFileSelectRequest> FileRequests { get; } = new();

        public List<ScriptFolderSelectRequest> FolderRequests { get; } = new();

        public List<ScriptToolTipRequest> ToolTips { get; } = new();

        public string ShowMessageBox(ScriptMessageBoxRequest request) => "OK";

        public string? ShowInputBox(ScriptInputBoxRequest request)
        {
            LastInputBox = request;
            return InputResult;
        }

        public IReadOnlyList<string> ShowFileSelect(ScriptFileSelectRequest request)
        {
            LastFileSelect = request;
            FileRequests.Add(request);
            return FileResult;
        }

        public string? ShowFolderSelect(ScriptFolderSelectRequest request)
        {
            LastFolderSelect = request;
            FolderRequests.Add(request);
            return FolderResult;
        }

        public void ShowToolTip(ScriptToolTipRequest request)
        {
            LastToolTip = request;
            ToolTips.Add(request);
        }
    }
}
