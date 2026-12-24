using AHK;
using Xunit;

namespace AutoHotkeySharp.Tests;

public sealed class EngineApiTests
{
    [Fact]
    public void ValidateAcceptsValidScript()
    {
        ScriptValidationResult result = new ScriptEngine().Validate("x := 1\nreturn x");
        Assert.True(result.IsValid);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ValidateReportsSyntaxErrorLineAndColumn()
    {
        ScriptValidationResult result = new ScriptEngine().Validate("x := 1\nif (x {");
        Assert.False(result.IsValid);
        ScriptDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(2, diagnostic.Line);
        Assert.Contains(")", diagnostic.Message);
        Assert.True(diagnostic.Column > 0);
    }

    [Fact]
    public void RunReturnsResultAndExitCode()
    {
        ScriptResult result = new ScriptEngine().Run("return 21 * 2");
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(42, Convert.ToInt64(result.ReturnValue));
        Assert.True(result.Elapsed >= TimeSpan.Zero);
    }

    [Fact]
    public void RunWithoutReturnYieldsEmptyString()
    {
        ScriptResult result = new ScriptEngine().Run("x := 1");
        Assert.Equal(string.Empty, result.ReturnValue);
    }

    [Fact]
    public void RunThrowsForInvalidSource()
    {
        AhkException exception = Assert.Throws<AhkException>(() => new ScriptEngine().Run("if ("));
        Assert.True(exception.Line > 0);
    }

    [Fact]
    public async Task RunAsyncExecutesScript()
    {
        ScriptEngine engine = new();
        ScriptResult result = await engine.RunAsync("return \"async\"");
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("async", result.ReturnValue);
    }

    [Fact]
    public async Task RunAsyncHonorsCancellation()
    {
        ScriptEngine engine = new();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => engine.RunAsync("return 1", null, cancelled.Token));

        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => engine.RunAsync("while (true) {\n}", null, timeout.Token));
    }

    [Fact]
    public void BuiltinVariablesUseScriptOptions()
    {
        var options = new ScriptOptions
        {
            ScriptId = "builtin.clear-recycle-bin",
            ScriptName = "清理回收站.ahk",
            ScriptDir = @"C:\Scripts",
            WorkingDir = @"C:\Temp",
        };

        string source = "return A_ScriptName . \"|\" . A_ScriptDir . \"|\" . A_WorkingDir . \"|\" . A_LineNumber";
        Assert.Equal(@"清理回收站.ahk|C:\Scripts|C:\Temp|1", ScriptTest.RunString(source, options));
    }

    [Fact]
    public void LineNumberReflectsStatementLine()
    {
        Assert.Equal(2, ScriptTest.RunInt("x := 1\nreturn A_LineNumber"));
    }

    [Fact]
    public void ScriptOptionsAcceptAbstractions()
    {
        var data = new FakeDataStore();
        var secrets = new FakeSecretStore();
        var ui = new FakeUiHost();
        var options = new ScriptOptions
        {
            ScriptId = "custom.script",
            Data = data,
            Secrets = secrets,
            Ui = ui,
        };

        data.Write("custom.script", "greeting", "hello");
        secrets.Write("script", "custom.script", "token", "secret");
        Assert.Equal("custom.script", options.ScriptId);
        Assert.Equal("hello", options.Data.Read("custom.script", "greeting"));
        Assert.Equal("secret", options.Secrets.Read("script", "custom.script", "token"));
        Assert.Equal("OK", options.Ui.ShowMessageBox(new ScriptMessageBoxRequest { Text = "hello" }));
    }

    sealed class FakeDataStore : IScriptDataStore
    {
        readonly Dictionary<string, string> _values = new();

        public string? Read(string scriptId, string key) =>
            _values.TryGetValue($"{scriptId}:{key}", out string? value) ? value : null;

        public void Write(string scriptId, string key, string jsonValue) =>
            _values[$"{scriptId}:{key}"] = jsonValue;

        public bool Delete(string scriptId, string key) => _values.Remove($"{scriptId}:{key}");
    }

    sealed class FakeSecretStore : ISecretStore
    {
        readonly Dictionary<string, string> _values = new();

        public string? Read(string ownerType, string ownerId, string name) =>
            _values.TryGetValue($"{ownerType}:{ownerId}:{name}", out string? value) ? value : null;

        public void Write(string ownerType, string ownerId, string name, string value) =>
            _values[$"{ownerType}:{ownerId}:{name}"] = value;

        public bool Delete(string ownerType, string ownerId, string name) =>
            _values.Remove($"{ownerType}:{ownerId}:{name}");
    }

    sealed class FakeUiHost : IScriptUiHost
    {
        public string ShowMessageBox(ScriptMessageBoxRequest request) => "OK";

        public string? ShowInputBox(ScriptInputBoxRequest request) => null;

        public IReadOnlyList<string> ShowFileSelect(ScriptFileSelectRequest request) => [];

        public string? ShowFolderSelect(ScriptFolderSelectRequest request) => null;

        public void ShowToolTip(ScriptToolTipRequest request)
        {
        }
    }
}
