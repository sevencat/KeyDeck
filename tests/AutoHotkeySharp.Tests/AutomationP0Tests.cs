using System.Diagnostics;
using System.Text;
using AHK;
using Xunit;

namespace AutoHotkeySharp.Tests;

public sealed class AutomationP0Tests
{
    // ---------- File / directory / recycle bin ----------

    [Fact]
    public void FileFunctions_ReadWriteCopyMoveDeleteAndDirectory_WorkInTempDirectory()
    {
        string directory = CreateTempDirectory();
        try
        {
            var options = new ScriptOptions { WorkingDir = directory };
            string source = """
                FileAppend("hello", "a.txt")
                FileAppend(" world", "a.txt")
                content := FileRead("a.txt")
                FileCopy("a.txt", "b.txt")
                FileMove("b.txt", "c.txt")
                FileAppend("d", "d1.txt")
                FileDelete("d*.txt")
                DirCreate("nested\dir")
                FileAppend("nested-file", "nested\dir\n.txt")
                dirExists := (FileExist("nested") = "D") ? 1 : 0
                return content . "|" . FileExist("a.txt") . "|" . FileExist("c.txt") . "|" . FileExist("z.txt") . "|" . FileExist("d1.txt") . "|" . dirExists . "|" . FileRead("nested\dir\n.txt")
                """;

            string result = ScriptTest.RunString(source, options);
            string[] parts = result.Split('|');
            Assert.Equal(7, parts.Length);
            Assert.Equal("hello world", parts[0]);
            Assert.NotEqual(string.Empty, parts[1]);
            Assert.NotEqual(string.Empty, parts[2]);
            Assert.Equal(string.Empty, parts[3]);
            Assert.Equal(string.Empty, parts[4]);
            Assert.Equal("1", parts[5]);
            Assert.Equal("nested-file", parts[6]);
            Assert.True(File.Exists(Path.Combine(directory, "a.txt")));
            Assert.True(File.Exists(Path.Combine(directory, "c.txt")));
            Assert.False(File.Exists(Path.Combine(directory, "d1.txt")));

            // Wildcard FileExist
            Assert.NotEqual(string.Empty, ScriptTest.RunString("return FileExist(\"*.txt\")", options));

            // FileRead max-chars option "m<N>"
            Assert.Equal("hello", ScriptTest.RunString("return FileRead(\"a.txt\", \"m5\")", options));

            // DirDelete: non-empty without recurse fails, with recurse succeeds
            Assert.Throws<AhkException>(() => ScriptTest.RunString("DirDelete(\"nested\")", options));
            Assert.Equal(string.Empty, ScriptTest.RunString("DirDelete(\"nested\", 1)\nreturn FileExist(\"nested\")", options));
            Assert.False(Directory.Exists(Path.Combine(directory, "nested")));

            // Copy overwrite flag
            File.WriteAllText(Path.Combine(directory, "src.txt"), "new");
            File.WriteAllText(Path.Combine(directory, "dst.txt"), "old");
            ScriptTest.Run("FileCopy(\"src.txt\", \"dst.txt\")", options);
            Assert.Equal("old", File.ReadAllText(Path.Combine(directory, "dst.txt")));
            ScriptTest.Run("FileCopy(\"src.txt\", \"dst.txt\", 1)", options);
            Assert.Equal("new", File.ReadAllText(Path.Combine(directory, "dst.txt")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FileRead_MissingFile_ThrowsAhkException()
    {
        AhkException exception = Assert.Throws<AhkException>(() => ScriptTest.Run("FileRead(\"definitely-missing-file.xyz\")"));
        Assert.True(exception.Line > 0);
    }

    [Fact]
    public void FileRecycle_MovesTempFileAway()
    {
        string directory = CreateTempDirectory();
        try
        {
            string file = Path.Combine(directory, "recycle-me.txt");
            File.WriteAllText(file, "trash");
            string result = ScriptTest.RunString("return FileRecycle(\"recycle-me.txt\")", new ScriptOptions { WorkingDir = directory });
            Assert.Equal(string.Empty, result);
            Assert.False(File.Exists(file));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void WorkingDirectory_CanBeChangedByFunctionAndVariable()
    {
        string root = CreateTempDirectory();
        try
        {
            string sub = Path.Combine(root, "sub");
            string other = Path.Combine(root, "other");
            Directory.CreateDirectory(sub);
            Directory.CreateDirectory(other);

            var options = new ScriptOptions { WorkingDir = sub };
            string source = """
                SetWorkingDir("../other")
                first := A_WorkingDir
                A_WorkingDir := "../sub"
                second := A_WorkingDir
                FileAppend("x", "rel.txt")
                return first . "|" . second
                """;

            string[] parts = ScriptTest.RunString(source, options).Split('|');
            Assert.Equal(Path.GetFullPath(other), parts[0], ignoreCase: true);
            Assert.Equal(Path.GetFullPath(sub), parts[1], ignoreCase: true);
            Assert.True(File.Exists(Path.Combine(sub, "rel.txt")));

            Assert.Throws<AhkException>(() => ScriptTest.Run("SetWorkingDir(\"missing-dir-xyz\")", options));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ---------- Process / Sleep / ExitApp ----------

    [Fact]
    public void RunAndRunWait_ExecuteProcess()
    {
        string source = """
            comspec := EnvGet("ComSpec")
            code := RunWait(comspec . " /c exit 7", "Hide")
            pid := Run(comspec . " /c exit 0", "Hide")
            Sleep(1)
            return code . "|" . (pid > 0 ? 1 : 0)
            """;
        Assert.Equal("7|1", ScriptTest.RunString(source));
    }

    [Fact]
    public async Task Sleep_HonorsCancellation()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new ScriptEngine().RunAsync("Sleep(5000)", null, cts.Token));
    }

    [Fact]
    public void ExitApp_AndExit_SetScriptExitCode()
    {
        ScriptEngine engine = new();
        Assert.Equal(3, engine.Run("ExitApp(3)").ExitCode);
        Assert.Equal(0, engine.Run("Exit").ExitCode);

        ScriptResult insideFunction = engine.Run("""
            Stop() {
                Exit(9)
            }
            Stop()
            return "unreachable"
            """);
        Assert.Equal(9, insideFunction.ExitCode);
        Assert.Equal(string.Empty, insideFunction.ReturnValue);
    }

    // ---------- Input forwarding ----------

    [Fact]
    public void InputFunctions_ForwardToInputHost()
    {
        var input = new FakeInputHost();
        var options = new ScriptOptions { Input = input };
        string source = """
            SendText("hello")
            Send("^c")
            Click("100 200 R")
            Click(2)
            Click("50 60 3")
            MouseMove(10, 20, 0, "R")
            prev := CoordMode("Mouse", "Screen")
            prev2 := CoordMode("Mouse")
            return prev . "|" . prev2
            """;

        Assert.Equal("Client|Screen", ScriptTest.RunString(source, options));
        Assert.Equal(
            [
                "SendText:hello",
                "Send:^c",
                "Click:Right:100:200:1",
                "Click:Left:::2",
                "Click:Left:50:60:3",
                "MouseMove:10:20:0:True",
                "CoordMode:mouse:Screen",
                "CoordMode:mouse:Screen",
            ],
            input.Calls);

        Assert.Throws<AhkException>(() => ScriptTest.Run("CoordMode(\"Bogus\", \"Screen\")"));
    }

    // ---------- MsgBox / ToolTip / Env ----------

    [Fact]
    public void MsgBoxAndToolTip_UseUiHost()
    {
        var ui = new FakeUiHost { MessageBoxResult = "Yes" };
        var options = new ScriptOptions { Ui = ui };
        string source = """
            result := MsgBox("Proceed?", "KeyDeck", "YesNo", 5)
            ToolTip("Saved", 10, 20, 2)
            return result
            """;

        Assert.Equal("Yes", ScriptTest.RunString(source, options));
        Assert.NotNull(ui.LastMessageBox);
        Assert.Equal("Proceed?", ui.LastMessageBox!.Text);
        Assert.Equal("KeyDeck", ui.LastMessageBox.Title);
        Assert.Equal("YesNo", ui.LastMessageBox.Options);
        Assert.Equal(5, ui.LastMessageBox.TimeoutSeconds);

        Assert.NotNull(ui.LastToolTip);
        Assert.Equal("Saved", ui.LastToolTip!.Text);
        Assert.Equal(10, ui.LastToolTip.X);
        Assert.Equal(20, ui.LastToolTip.Y);
        Assert.Equal(2, ui.LastToolTip.Id);

        // Without a UI host these functions are silent no-ops.
        Assert.Equal("OK", ScriptTest.RunString("return MsgBox(\"hello\")"));
        Assert.Equal(string.Empty, ScriptTest.RunString("return ToolTip(\"hello\")"));
    }

    [Fact]
    public void EnvGetAndEnvSet_RoundTripAndDelete()
    {
        string name = "KEYDECK_AHK_TEST_" + Guid.NewGuid().ToString("N");
        try
        {
            string source = $"""
                EnvSet("{name}", "value-1")
                first := EnvGet("{name}")
                EnvSet("{name}", "")
                second := EnvGet("{name}")
                return first . "|" . second
                """;
            Assert.Equal("value-1|", ScriptTest.RunString(source));
            Assert.Null(Environment.GetEnvironmentVariable(name));
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    // ---------- ListView/Window automation (real but self-owned window) ----------

    [Fact]
    public void WindowFunctions_WorkOnSelfOwnedWindow()
    {
        string title = "KeyDeckAhkTest_" + Guid.NewGuid().ToString("N");
        string nonce = Guid.NewGuid().ToString("N");
        IntPtr hwnd = TestWindow.Create(title);
        Assert.NotEqual(IntPtr.Zero, hwnd);
        long id = hwnd.ToInt64();
        using Process currentProcess = Process.GetProcessById(Environment.ProcessId);
        string exeName = currentProcess.ProcessName + ".exe";

        try
        {
            string source = $$"""
                found := WinExist("ahk_id " . {{id}})
                title := WinGetTitle("ahk_id " . {{id}})
                cls := WinGetClass("ahk_id " . {{id}})
                byClass := WinExist("ahk_id " . {{id}} . " ahk_class Static")
                byPid := WinExist("ahk_id " . {{id}} . " ahk_pid " . {{Environment.ProcessId}})
                byExe := WinExist("ahk_id " . {{id}} . " ahk_exe " . "{{exeName}}")
                WinMove(-3100, -3000, 320, 240, "ahk_id " . {{id}})
                pos := WinGetPos("ahk_id " . {{id}})
                WinMinimize("ahk_id " . {{id}})
                WinMaximize("ahk_id " . {{id}})
                WinRestore("ahk_id " . {{id}})
                waitFound := WinWait("ahk_id " . {{id}}, "", 0.1)
                waitMissing := WinWait("KeyDeckMissing_{{nonce}}", "", 0.05)
                zero := WinActive("KeyDeckMissing_{{nonce}}")
                WinActivate("ahk_id " . {{id}})
                return found . "|" . title . "|" . cls . "|" . byClass . "|" . byPid . "|" . byExe . "|" . pos[1] . "|" . pos[2] . "|" . pos[3] . "|" . pos[4] . "|" . waitFound . "|" . waitMissing . "|" . zero
                """;

            string result = ScriptTest.RunString(source);
            string[] parts = result.Split('|');
            Assert.Equal(13, parts.Length);
            Assert.Equal(id.ToString(), parts[0]);
            Assert.Equal(title, parts[1]);
            Assert.Equal("Static", parts[2], ignoreCase: true);
            Assert.Equal(id.ToString(), parts[3]);
            Assert.Equal(id.ToString(), parts[4]);
            Assert.Equal(id.ToString(), parts[5]);
            Assert.Equal("-3100", parts[6]);
            Assert.Equal("-3000", parts[7]);
            Assert.Equal("320", parts[8]);
            Assert.Equal("240", parts[9]);
            Assert.Equal(id.ToString(), parts[10]);
            Assert.Equal("0", parts[11]);
            Assert.Equal("0", parts[12]);
        }
        finally
        {
            if (TestWindow.IsWindow(hwnd))
                TestWindow.DestroyWindow(hwnd);
        }
    }

    [Fact]
    public void SetTitleMatchMode_ChangesTitleMatching()
    {
        string title = "KeyDeckAhkTitle_" + Guid.NewGuid().ToString("N");
        string prefix = title[..22];
        string nonce = Guid.NewGuid().ToString("N");
        IntPtr hwnd = TestWindow.Create(title);
        Assert.NotEqual(IntPtr.Zero, hwnd);
        long id = hwnd.ToInt64();

        try
        {
            string source = $$"""
                prevDefault := SetTitleMatchMode(3)
                exactPartial := WinExist("{{prefix}}")
                exactFull := WinExist("{{title}}")
                prevStarts := SetTitleMatchMode(1)
                startsPartial := WinExist("{{prefix}}")
                prevRegex := SetTitleMatchMode("RegEx")
                regexMatch := WinExist("^{{prefix}}.*$")
                prevBack := SetTitleMatchMode(2)
                containsPartial := WinExist("{{prefix}}")
                started := A_TickCount
                waited := WinWaitActive("KeyDeckNoSuchWindow_{{nonce}}", "", 0.05)
                elapsed := A_TickCount - started
                return prevDefault . "|" . exactPartial . "|" . exactFull . "|" . prevStarts . "|" . startsPartial . "|" . prevRegex . "|" . regexMatch . "|" . prevBack . "|" . containsPartial . "|" . waited . "|" . (elapsed >= 30 ? 1 : 0)
                """;

            string[] parts = ScriptTest.RunString(source).Split('|');
            Assert.Equal(11, parts.Length);
            Assert.Equal("2", parts[0]);
            Assert.Equal("0", parts[1]);
            Assert.Equal(id.ToString(), parts[2]);
            Assert.Equal("3", parts[3]);
            Assert.Equal(id.ToString(), parts[4]);
            Assert.Equal("1", parts[5]);
            Assert.Equal(id.ToString(), parts[6]);
            Assert.Equal("RegEx", parts[7]);
            Assert.Equal(id.ToString(), parts[8]);
            Assert.Equal("0", parts[9]);
            Assert.Equal("1", parts[10]);
        }
        finally
        {
            if (TestWindow.IsWindow(hwnd))
                TestWindow.DestroyWindow(hwnd);
        }
    }

    [Fact]
    public void WinClose_PostsCloseMessageAndWindowIsDestroyed()
    {
        string title = "KeyDeckAhkClose_" + Guid.NewGuid().ToString("N");
        IntPtr hwnd = TestWindow.Create(title);
        Assert.NotEqual(IntPtr.Zero, hwnd);
        long id = hwnd.ToInt64();

        try
        {
            string result = ScriptTest.RunString("return WinClose(\"ahk_id \" . " + id + ")");
            Assert.Equal(string.Empty, result);
            Assert.True(TestWindow.PumpUntil(() => !TestWindow.IsWindow(hwnd), TimeSpan.FromSeconds(2)));
        }
        finally
        {
            if (TestWindow.IsWindow(hwnd))
                TestWindow.DestroyWindow(hwnd);
        }
    }

    // ---------- Builtin variables ----------

    [Fact]
    public void BuiltinVariables_ExposeSystemInformation()
    {
        var options = new ScriptOptions
        {
            ScriptId = "test.vars",
            ScriptName = "vars.ahk",
            ScriptDir = @"C:\Scripts",
        };
        string source = """
            return A_TickCount . "|" . A_ScriptName . "|" . A_ScriptDir . "|" . A_UserName . "|" . A_ComputerName . "|" . A_Temp . "|" . A_WinDir . "|" . A_ProgramFiles . "|" . A_MyDocuments . "|" . A_AppData . "|" . A_IsAdmin . "|" . A_ScreenWidth . "|" . A_ScreenHeight . "|" . A_LineNumber . "|" . A_LastError . "|" . A_Now
            """;
        string[] parts = ScriptTest.RunString(source, options).Split('|');
        Assert.Equal(16, parts.Length);
        Assert.True(long.Parse(parts[0]) > 0);
        Assert.Equal("vars.ahk", parts[1]);
        Assert.Equal(@"C:\Scripts", parts[2]);
        Assert.Equal(Environment.UserName, parts[3]);
        Assert.Equal(Environment.MachineName, parts[4]);
        Assert.Equal(Environment.GetEnvironmentVariable("TEMP") ?? Path.GetTempPath(), parts[5]);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.Windows), parts[6]);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), parts[7]);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), parts[8]);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), parts[9]);
        Assert.True(parts[10] is "0" or "1");
        Assert.True(int.Parse(parts[11]) >= 0);
        Assert.True(int.Parse(parts[12]) >= 0);
        Assert.Equal("1", parts[13]);
        _ = long.Parse(parts[14]);
        Assert.Equal(14, parts[15].Length);
        Assert.True(parts[15].All(char.IsDigit));
    }

    [Fact]
    public void ClipboardVariable_CanBeReadAndAssigned()
    {
        string previous = ScriptTest.RunString("return A_Clipboard");
        try
        {
            const string value = "keydeck-clipboard-test";
            string read = ScriptTest.RunString("A_Clipboard := \"" + value + "\"\nreturn A_Clipboard");
            Assert.Equal(value, read);
        }
        finally
        {
            ScriptTest.Run("A_Clipboard := " + ToAhkStringLiteral(previous));
        }
    }

    [Fact]
    public void ScriptDataDir_IsCreatedUnderLocalAppData()
    {
        string id = "test.data." + Guid.NewGuid().ToString("N");
        string expectedDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KeyDeck",
            "ScriptData",
            id);
        try
        {
            string actual = ScriptTest.RunString("return A_ScriptDataDir", new ScriptOptions { ScriptId = id });
            Assert.Equal(expectedDirectory + Path.DirectorySeparatorChar, actual);
            Assert.True(Directory.Exists(expectedDirectory));
        }
        finally
        {
            if (Directory.Exists(expectedDirectory))
                Directory.Delete(expectedDirectory, recursive: true);
        }
    }

    // ---------- Script data / secrets ----------

    [Fact]
    public void DataFunctions_PersistJsonValuesPerScript()
    {
        var store = new FakeDataStore();
        var options = new ScriptOptions { ScriptId = "custom.data", Data = store };
        string source = """
            DataWrite("name", "keydeck")
            DataWrite("keep", "literal")
            DataWrite("items", [1, 2, "x"])
            DataWrite("map", Map("a", 1, "b", "two"))
            msg := DataRead("name") . "|" . DataRead("items")[3] . "|" . DataRead("map")["b"] . "|" . DataRead("missing", "dflt")
            DataDelete("name")
            return msg . "|" . DataRead("name", "gone")
            """;

        Assert.Equal("keydeck|x|two|dflt|gone", ScriptTest.RunString(source, options));
        Assert.Equal("\"literal\"", store.Values["custom.data:keep"]);
        Assert.Equal("[1,2,\"x\"]", store.Values["custom.data:items"]);
        Assert.Contains("\"two\"", store.Values["custom.data:map"]);
        Assert.False(store.Values.ContainsKey("custom.data:name"));

        // Values persist across runs sharing the store and stay isolated per script id.
        Assert.Equal(2L, ScriptTest.RunInt("return DataRead(\"items\")[2]", options));
        Assert.Equal("dflt", ScriptTest.RunString(
            "return DataRead(\"items\", \"dflt\")",
            new ScriptOptions { ScriptId = "other.script", Data = store }));

        Assert.Throws<AhkException>(() => ScriptTest.Run("DataWrite(\"k\", 1)", new ScriptOptions { ScriptId = "x" }));
    }

    [Fact]
    public void SecretFunctions_UseScriptOwner()
    {
        var secrets = new FakeSecretStore();
        var options = new ScriptOptions { ScriptId = "custom.secret", Secrets = secrets };
        string result = ScriptTest.RunString("""
            SecretWrite("token", "s3cr3t")
            value := SecretRead("token")
            SecretDelete("token")
            return value . "|" . SecretRead("token")
            """, options);

        Assert.Equal("s3cr3t|", result);
        Assert.Contains("script:custom.secret:token", secrets.WrittenKeys);
        Assert.False(secrets.Values.ContainsKey("script:custom.secret:token"));
        Assert.Throws<AhkException>(() => ScriptTest.Run("SecretRead(\"token\")"));
    }

    // ---------- Helpers / fakes ----------

    static string CreateTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "KeyDeckAhkTests_" + Guid.NewGuid().ToString("N"));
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

    sealed class FakeInputHost : IScriptInputHost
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
    }

    sealed class FakeUiHost : IScriptUiHost
    {
        public string MessageBoxResult { get; set; } = "OK";

        public ScriptMessageBoxRequest? LastMessageBox { get; private set; }

        public ScriptToolTipRequest? LastToolTip { get; private set; }

        public string ShowMessageBox(ScriptMessageBoxRequest request)
        {
            LastMessageBox = request;
            return MessageBoxResult;
        }

        public string? ShowInputBox(ScriptInputBoxRequest request) => null;

        public IReadOnlyList<string> ShowFileSelect(ScriptFileSelectRequest request) => [];

        public string? ShowFolderSelect(ScriptFolderSelectRequest request) => null;

        public void ShowToolTip(ScriptToolTipRequest request) => LastToolTip = request;
    }

    sealed class FakeDataStore : IScriptDataStore
    {
        public Dictionary<string, string> Values { get; } = new();

        public string? Read(string scriptId, string key) =>
            Values.TryGetValue($"{scriptId}:{key}", out string? value) ? value : null;

        public void Write(string scriptId, string key, string jsonValue) =>
            Values[$"{scriptId}:{key}"] = jsonValue;

        public bool Delete(string scriptId, string key) =>
            Values.Remove($"{scriptId}:{key}");
    }

    sealed class FakeSecretStore : ISecretStore
    {
        public Dictionary<string, string> Values { get; } = new();

        public List<string> WrittenKeys { get; } = new();

        public string? Read(string ownerType, string ownerId, string name) =>
            Values.TryGetValue($"{ownerType}:{ownerId}:{name}", out string? value) ? value : null;

        public void Write(string ownerType, string ownerId, string name, string value)
        {
            string key = $"{ownerType}:{ownerId}:{name}";
            WrittenKeys.Add(key);
            Values[key] = value;
        }

        public bool Delete(string ownerType, string ownerId, string name) =>
            Values.Remove($"{ownerType}:{ownerId}:{name}");
    }
}
