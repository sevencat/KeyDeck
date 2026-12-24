using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using AHK;
using AwAUI.Platform;
using AwAUI.Threading;
using KeyDeck.Scripts;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;
using KeyDeck.UI.ScriptUi;
using Xunit;

namespace KeyDeck.App.Tests;

public sealed class ScriptDataAndUiHostTests : IDisposable
{
    readonly string _databaseDirectory;

    public ScriptDataAndUiHostTests()
    {
        _databaseDirectory = Path.Combine(Path.GetTempPath(), "KeyDeckAppTests_" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_databaseDirectory))
                Directory.Delete(_databaseDirectory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public async Task ScriptDataFunctions_PersistJsonInBliteAndStayIsolatedPerScript()
    {
        string scriptId = "test.data." + Guid.NewGuid().ToString("N");
        string otherId = "test.data.other." + Guid.NewGuid().ToString("N");
        string dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KeyDeck",
            "ScriptData",
            scriptId);
        const string source = """
            DataWrite("name", "keydeck")
            DataWrite("keep", "literal")
            DataWrite("count", 3)
            DataWrite("items", [1, 2, "x"])
            DataWrite("map", Map("a", 1, "b", "two"))
            msg := DataRead("name") . "|" . DataRead("items")[3] . "|" . DataRead("map")["b"] . "|" . DataRead("missing", "dflt")
            DataDelete("name")
            return msg . "|" . DataRead("name", "gone")
            """;

        try
        {
            using (var database = new KeyDeckDatabase(_databaseDirectory))
            {
                var runtime = new KeyDeckScriptRuntime(database);
                var script = new ScriptRecord
                {
                    Id = scriptId,
                    Name = "数据测试",
                    Source = source,
                };

                ScriptResult result = await runtime.RunAsync(script);
                Assert.Equal("keydeck|x|two|dflt|gone", ToText(result.ReturnValue));

                Assert.Null(database.ScriptData.GetJson(scriptId, "name"));
                Assert.Equal("\"literal\"", database.ScriptData.GetJson(scriptId, "keep"));
                Assert.Equal("3", database.ScriptData.GetJson(scriptId, "count"));
                Assert.Equal("[1,2,\"x\"]", database.ScriptData.GetJson(scriptId, "items"));
                string? mapJson = database.ScriptData.GetJson(scriptId, "map");
                Assert.NotNull(mapJson);
                using (JsonDocument map = JsonDocument.Parse(mapJson!))
                {
                    Assert.Equal(1, map.RootElement.GetProperty("a").GetInt64());
                    Assert.Equal("two", map.RootElement.GetProperty("b").GetString());
                }

                Assert.Null(database.ScriptData.GetJson(otherId, "items"));
                Assert.Equal(4, database.ScriptData.List(scriptId).Count);

                string dataDir = ToText((await runtime.RunAsync(new ScriptRecord
                {
                    Id = scriptId,
                    Name = "数据目录",
                    Source = "return A_ScriptDataDir",
                })).ReturnValue);
                Assert.Equal(dataDirectory + Path.DirectorySeparatorChar, dataDir);
                Assert.True(Directory.Exists(dataDirectory));
            }

            using (var reopened = new KeyDeckDatabase(_databaseDirectory))
            {
                var runtime = new KeyDeckScriptRuntime(reopened);
                string result = ToText((await runtime.RunAsync(new ScriptRecord
                {
                    Id = scriptId,
                    Name = "读取",
                    Source = "return DataRead(\"items\")[3] . \"|\" . DataRead(\"count\")",
                })).ReturnValue);
                Assert.Equal("x|3", result);

                string isolated = ToText((await runtime.RunAsync(new ScriptRecord
                {
                    Id = otherId,
                    Name = "隔离",
                    Source = "return DataRead(\"items\", \"missing\")",
                })).ReturnValue);
                Assert.Equal("missing", isolated);
            }
        }
        finally
        {
            try
            {
                if (Directory.Exists(dataDirectory))
                    Directory.Delete(dataDirectory, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    [Fact]
    public async Task ScriptSecretFunctions_StoreDpapiCiphertextAndIsolateOwners()
    {
        string scriptId = "test.secret.a." + Guid.NewGuid().ToString("N");
        string otherId = "test.secret.b." + Guid.NewGuid().ToString("N");
        string emptyId = "test.secret.c." + Guid.NewGuid().ToString("N");
        const string secretA = "sk-keydeck-secret-A-9f3a7c1b";
        const string secretB = "sk-keydeck-secret-B-8b2d1e4f";

        using (var database = new KeyDeckDatabase(_databaseDirectory))
        {
            var runtime = new KeyDeckScriptRuntime(database);

            string readA = ToText((await runtime.RunAsync(new ScriptRecord
            {
                Id = scriptId,
                Name = "机密 A",
                Source = WriteAndReadSecret(secretA),
            })).ReturnValue);
            string readB = ToText((await runtime.RunAsync(new ScriptRecord
            {
                Id = otherId,
                Name = "机密 B",
                Source = WriteAndReadSecret(secretB),
            })).ReturnValue);

            Assert.Equal(secretA, readA);
            Assert.Equal(secretB, readB);
            Assert.Equal(secretA, database.Secrets.Read("script", scriptId, "apiKey"));
            Assert.Equal(secretB, database.Secrets.Read("script", otherId, "apiKey"));
            Assert.Equal(["apiKey"], database.Secrets.ListNames("script", scriptId));
            Assert.Equal(["apiKey"], database.Secrets.ListNames("script", otherId));

            string isolated = ToText((await runtime.RunAsync(new ScriptRecord
            {
                Id = emptyId,
                Name = "机密隔离",
                Source = "return SecretRead(\"apiKey\")",
            })).ReturnValue);
            Assert.Equal(string.Empty, isolated);

            SecretRecord? record = await database.Context.Secrets.FindByIdAsync(
                SecretRecord.MakeId("script", scriptId, "apiKey"));
            Assert.NotNull(record);
            Assert.True(record!.ProtectedBlob.Length > 0);
            Assert.NotEqual(Encoding.UTF8.GetBytes(secretA), record.ProtectedBlob);
            Assert.DoesNotContain(secretA, Encoding.UTF8.GetString(record.ProtectedBlob));
            Assert.Equal("script", record.OwnerType);
            Assert.Equal(scriptId, record.OwnerId);
            Assert.Equal("apiKey", record.Name);
        }

        foreach (string path in Directory.GetFiles(_databaseDirectory, "*", SearchOption.AllDirectories))
        {
            string content = Encoding.UTF8.GetString(File.ReadAllBytes(path));
            Assert.DoesNotContain(secretA, content);
            Assert.DoesNotContain(secretB, content);
        }

        using (var reopened = new KeyDeckDatabase(_databaseDirectory))
        {
            var runtime = new KeyDeckScriptRuntime(reopened);
            Assert.Equal(secretA, reopened.Secrets.Read("script", scriptId, "apiKey"));

            string afterDelete = ToText((await runtime.RunAsync(new ScriptRecord
            {
                Id = scriptId,
                Name = "删除机密",
                Source = """
                    SecretDelete("apiKey")
                    return SecretRead("apiKey")
                    """,
            })).ReturnValue);
            Assert.Equal(string.Empty, afterDelete);
            Assert.Null(reopened.Secrets.Read("script", scriptId, "apiKey"));
            Assert.Equal(secretB, reopened.Secrets.Read("script", otherId, "apiKey"));
        }
    }

    [Fact]
    public async Task ScriptRuntime_CreateOptions_WiresStoresAndUiHost()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        using var dispatcher = new FakeUiDispatcher();
        var presenter = new FakeDialogPresenter(dispatcher.ThreadId);
        using var uiHost = new AwAuiScriptUiHost(dispatcher, presenter);
        var runtime = new KeyDeckScriptRuntime(database, uiHost);

        Assert.True(runtime.Validate("DataWrite(\"k\", 1)").IsValid);

        ScriptOptions options = runtime.CreateOptions(
            new ScriptRecord { Id = "script.options", Name = "选项", FileName = "file.ahk" },
            @"C:\scripts",
            @"C:\work");
        Assert.Equal("script.options", options.ScriptId);
        Assert.Equal("选项", options.ScriptName);
        Assert.Equal(@"C:\scripts", options.ScriptDir);
        Assert.Equal(@"C:\work", options.WorkingDir);
        Assert.Same(uiHost, options.Ui);
        Assert.NotNull(options.Data);
        Assert.NotNull(options.Secrets);

        options.Data!.Write("script.options", "key", "123");
        Assert.Equal("123", database.ScriptData.GetJson("script.options", "key"));
        options.Secrets!.Write("script", "script.options", "token", "plain-secret");
        Assert.Equal("plain-secret", database.Secrets.Read("script", "script.options", "token"));

        string result = ToText((await runtime.RunAsync(new ScriptRecord
        {
            Id = "script.options",
            Name = "消息框",
            Source = "return MsgBox(\"hello\", \"Title\", \"YesNo\")",
        })).ReturnValue);
        Assert.Equal("Yes", result);
        Assert.False(presenter.WrongThread);
        Assert.Contains("msgbox:hello:Title:YesNo:", presenter.Calls);
    }

    [Fact]
    public void AwAuiScriptUiHost_DispatchesEveryCallToUiThreadAndReturnsResults()
    {
        using var dispatcher = new FakeUiDispatcher();
        var presenter = new FakeDialogPresenter(dispatcher.ThreadId)
        {
            MessageResult = "OK",
            InputResult = "typed value",
            FileResult = ["C:\\picked\\a.txt", "C:\\picked\\b.txt"],
            FolderResult = "C:\\picked",
        };
        using var host = new AwAuiScriptUiHost(dispatcher, presenter);
        using var toolTipSeen = new ManualResetEventSlim(false);
        presenter.OnToolTip = _ => toolTipSeen.Set();

        Assert.Equal("OK", host.ShowMessageBox(new ScriptMessageBoxRequest
        {
            Text = "提示",
            Title = "标题",
            Options = "OKCancel",
            TimeoutSeconds = 5,
        }));
        Assert.Equal("typed value", host.ShowInputBox(new ScriptInputBoxRequest
        {
            Prompt = "输入",
            Title = "输入标题",
            DefaultValue = "默认",
            Options = "Password",
        }));
        Assert.Equal(["C:\\picked\\a.txt", "C:\\picked\\b.txt"], host.ShowFileSelect(new ScriptFileSelectRequest
        {
            Title = "选文件",
            Filter = "*.txt",
            Multiple = true,
            Save = false,
        }));
        Assert.Equal("C:\\picked", host.ShowFolderSelect(new ScriptFolderSelectRequest
        {
            Title = "选目录",
            DefaultDirectory = "C:\\",
        }));

        host.ShowToolTip(new ScriptToolTipRequest { Text = "tooltip text", X = 12, Y = 34, Id = 2, DurationMs = 500 });
        Assert.True(toolTipSeen.Wait(TimeSpan.FromSeconds(2)));
        Assert.Equal("tooltip text", presenter.LastToolTip?.Text);
        Assert.Equal(12, presenter.LastToolTip?.X);
        Assert.Equal(34, presenter.LastToolTip?.Y);
        Assert.Equal(2, presenter.LastToolTip?.Id);
        Assert.Equal(500, presenter.LastToolTip?.DurationMs);

        Assert.False(presenter.WrongThread);
        Assert.True(dispatcher.PostCount >= 5);
        Assert.Contains(presenter.Calls, call => call.StartsWith("msgbox:提示:标题:OKCancel:5", StringComparison.Ordinal));
        Assert.Contains(presenter.Calls, call => call.StartsWith("input:输入:输入标题:默认:Password", StringComparison.Ordinal));
        Assert.Contains(presenter.Calls, call => call.StartsWith("file:选文件:*.txt:True:False", StringComparison.Ordinal));
        Assert.Contains(presenter.Calls, call => call.StartsWith("folder:选目录:C:\\", StringComparison.Ordinal));
        Assert.Contains("tooltip:tooltip text", presenter.Calls);
    }

    [Fact]
    public void ScriptDialogs_ParsesMessageBoxButtonsAndFilePickFilters()
    {
        Assert.Equal(["OK"], ScriptDialogs.ParseMessageBoxButtons(null));
        Assert.Equal(["OK"], ScriptDialogs.ParseMessageBoxButtons(""));
        Assert.Equal(["OK", "Cancel"], ScriptDialogs.ParseMessageBoxButtons("OKCancel"));
        Assert.Equal(["Yes", "No"], ScriptDialogs.ParseMessageBoxButtons("YesNo Icon!"));
        Assert.Equal(["Yes", "No", "Cancel"], ScriptDialogs.ParseMessageBoxButtons("YesNoCancel T5"));
        Assert.Equal(["Retry", "Cancel"], ScriptDialogs.ParseMessageBoxButtons("RetryCancel"));
        Assert.Equal(["Abort", "Retry", "Ignore"], ScriptDialogs.ParseMessageBoxButtons("AbortRetryIgnore"));

        Assert.Equal("Cancel", ScriptDialogs.DefaultMessageBoxCloseResult(["OK", "Cancel"]));
        Assert.Equal("No", ScriptDialogs.DefaultMessageBoxCloseResult(["Yes", "No"]));
        Assert.Equal("OK", ScriptDialogs.DefaultMessageBoxCloseResult(["OK"]));

        FilePickerOptions defaultOptions = ScriptDialogs.BuildFilePickerOptions(new ScriptFileSelectRequest { Title = "选择" });
        Assert.Equal("选择", defaultOptions.Title);
        Assert.False(defaultOptions.AllowMultiple);
        FilePickerFileType defaultType = Assert.Single(defaultOptions.FileTypes);
        Assert.Contains("*", defaultType.Patterns);

        FilePickerOptions options = ScriptDialogs.BuildFilePickerOptions(new ScriptFileSelectRequest
        {
            Filter = "文本文件 (*.txt;*.md), 所有文件 (*.*)",
            Multiple = true,
        });
        Assert.Equal("选择文件", options.Title);
        Assert.True(options.AllowMultiple);
        Assert.Equal(2, options.FileTypes.Count);
        Assert.Equal("文本文件", options.FileTypes[0].Name);
        Assert.Equal(["*.txt", "*.md"], options.FileTypes[0].Patterns);
        Assert.Equal("所有文件", options.FileTypes[1].Name);
        Assert.Contains("*.*", options.FileTypes[1].Patterns);

        FilePickerOptions saveOptions = ScriptDialogs.BuildFilePickerOptions(new ScriptFileSelectRequest
        {
            Filter = "*.exe;*.lnk",
            Save = true,
            Multiple = true,
        });
        Assert.Equal("保存文件", saveOptions.Title);
        Assert.False(saveOptions.AllowMultiple);
        FilePickerFileType exeType = Assert.Single(saveOptions.FileTypes);
        Assert.Equal(["*.exe", "*.lnk"], exeType.Patterns);
    }

    static string WriteAndReadSecret(string value) =>
        $"SecretWrite(\"apiKey\", \"{value}\")\nreturn SecretRead(\"apiKey\")";

    static string ToText(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

    sealed class FakeUiDispatcher : IDispatcher, IDisposable
    {
        readonly BlockingCollection<Action> _queue = new();
        readonly Thread _thread;
        int _threadId;
        int _postCount;

        public FakeUiDispatcher()
        {
            using var started = new ManualResetEventSlim(false);
            _thread = new Thread(() =>
            {
                _threadId = Environment.CurrentManagedThreadId;
                started.Set();
                foreach (Action action in _queue.GetConsumingEnumerable())
                {
                    try
                    {
                        action();
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                    }
                }
            })
            {
                IsBackground = true,
                Name = "FakeAwAuiUiThread",
            };
            _thread.Start();
            started.Wait();
        }

        public int ThreadId => _threadId;

        public int PostCount => Volatile.Read(ref _postCount);

        public bool CheckAccess() => Environment.CurrentManagedThreadId == _threadId;

        public void Post(Action action)
        {
            Interlocked.Increment(ref _postCount);
            _queue.Add(action);
        }

        public void Dispose() => _queue.CompleteAdding();
    }

    sealed class FakeDialogPresenter : IScriptDialogPresenter
    {
        readonly int _uiThreadId;

        public FakeDialogPresenter(int uiThreadId) => _uiThreadId = uiThreadId;

        public List<string> Calls { get; } = new();

        public bool WrongThread { get; private set; }

        public string MessageResult { get; set; } = "Yes";

        public string? InputResult { get; set; }

        public IReadOnlyList<string> FileResult { get; set; } = [];

        public string? FolderResult { get; set; }

        public ScriptToolTipRequest? LastToolTip { get; private set; }

        public Action<ScriptToolTipRequest>? OnToolTip { get; set; }

        public Task<string> ShowMessageBoxAsync(ScriptMessageBoxRequest request, CancellationToken cancellationToken = default)
        {
            CheckThread();
            Calls.Add($"msgbox:{request.Text}:{request.Title}:{request.Options}:{request.TimeoutSeconds?.ToString(CultureInfo.InvariantCulture) ?? string.Empty}");
            return Task.FromResult(MessageResult);
        }

        public Task<string?> ShowInputBoxAsync(ScriptInputBoxRequest request, CancellationToken cancellationToken = default)
        {
            CheckThread();
            Calls.Add($"input:{request.Prompt}:{request.Title}:{request.DefaultValue}:{request.Options}");
            return Task.FromResult(InputResult);
        }

        public Task<IReadOnlyList<string>> ShowFileSelectAsync(
            ScriptFileSelectRequest request,
            CancellationToken cancellationToken = default)
        {
            CheckThread();
            Calls.Add($"file:{request.Title}:{request.Filter}:{request.Multiple}:{request.Save}");
            return Task.FromResult(FileResult);
        }

        public Task<string?> ShowFolderSelectAsync(
            ScriptFolderSelectRequest request,
            CancellationToken cancellationToken = default)
        {
            CheckThread();
            Calls.Add($"folder:{request.Title}:{request.DefaultDirectory}");
            return Task.FromResult(FolderResult);
        }

        public void ShowToolTip(ScriptToolTipRequest request)
        {
            CheckThread();
            LastToolTip = request;
            Calls.Add($"tooltip:{request.Text}");
            OnToolTip?.Invoke(request);
        }

        void CheckThread()
        {
            if (Environment.CurrentManagedThreadId != _uiThreadId)
                WrongThread = true;
        }
    }
}
