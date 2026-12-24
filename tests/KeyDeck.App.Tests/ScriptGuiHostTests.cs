using System.Collections.Concurrent;
using AHK;
using AwAUI.Threading;
using KeyDeck.Scripts;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;
using KeyDeck.UI.ScriptUi;
using Xunit;

namespace KeyDeck.App.Tests;

public sealed class ScriptGuiHostTests : IDisposable
{
    readonly string _databaseDirectory;

    public ScriptGuiHostTests()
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
    public async Task KeyDeckScriptRuntime_WiresGuiHostAndAwAuiHostMarshalsToUiThread()
    {
        using var database = new KeyDeckDatabase(_databaseDirectory);
        using var dispatcher = new FakeUiDispatcher();
        var dialogs = new FakeDialogPresenter(dispatcher.ThreadId);
        var gui = new FakeGuiPresenter(dispatcher.ThreadId);
        using var host = new AwAuiScriptUiHost(dispatcher, dialogs, gui);
        var runtime = new KeyDeckScriptRuntime(database, host);

        ScriptOptions options = runtime.CreateOptions("script.gui", "GUI 宿主");
        Assert.Same(host, options.GuiHost);

        const string source = """
            g := Gui("+Resize", "宿主测试")
            g.AddEdit("w200 vName", "")
            btn := g.AddButton("w80", "确定")
            g.AddText("w200 vOut", "")
            btn.OnEvent("Click", OnClick)
            g.OnEvent("Close", (*) => 0)
            g.Show()
            return "gui"

            OnClick(*) {
                global g
                g["Out"].Value := "你好，" . g["Name"].Value
            }
            """;

        Task<ScriptResult> task = runtime.RunAsync(new ScriptRecord
        {
            Id = "script.gui",
            Name = "GUI 宿主",
            Source = source,
        });

        WaitUntil(() => gui.TryGetSink("gui1", out _), "gui window to be shown");
        ScriptUiWindowModel shown = Assert.Single(gui.ShownWindows);
        Assert.Equal("gui1", shown.Id);
        Assert.Equal("宿主测试", shown.Title);
        Assert.True(shown.Resizable);
        Assert.Equal(3, shown.Controls.Count);
        Assert.Equal(ScriptUiControlTypes.Edit, shown.Controls[0].Type);
        Assert.Equal("宿主测试", gui.Calls[0]);

        gui.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "Edit1",
            EventName = "Change",
            Value = "KeyDeck",
        });
        gui.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "Button1",
            EventName = "Click",
        });

        WaitUntil(
            () => gui.LatestSnapshot?.Controls.Any(control => control.Name == "Out" && control.Text == "你好，KeyDeck") == true,
            "control update to reach the presenter");
        Assert.False(task.IsCompleted);

        gui.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Close" });
        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("gui", result.ReturnValue);
        Assert.Equal(["gui1"], gui.ClosedWindows);
        Assert.False(gui.WrongThread);
        Assert.False(dialogs.WrongThread);
        Assert.True(dispatcher.PostCount > 0);
    }

    [Fact]
    public async Task AwAuiScriptUiHost_DispatchesMenuCallsOnUiThread()
    {
        using var dispatcher = new FakeUiDispatcher();
        var dialogs = new FakeDialogPresenter(dispatcher.ThreadId);
        var gui = new FakeGuiPresenter(dispatcher.ThreadId);
        using var host = new AwAuiScriptUiHost(dispatcher, dialogs, gui);

        const string source = """
            m := Menu()
            m.Add("第一项", OnItem)
            m.Add()
            m.Add("第二项")
            m.Show(30, 40)
            return "menu"

            OnItem(name, pos, menu) {
                ExitApp(pos)
            }
            """;

        Task<ScriptResult> task = new ScriptEngine().RunAsync(source, new ScriptOptions { GuiHost = host });
        WaitUntil(() => gui.TryGetSink("menu1", out _), "menu to be shown");

        ScriptUiMenuModel menu = Assert.Single(gui.ShownMenus);
        Assert.Equal("menu1", menu.Id);
        Assert.Equal((30, 40), gui.MenuPositions["menu1"]);
        Assert.Equal(3, menu.Items.Count);
        Assert.True(menu.Items[1].IsSeparator);

        gui.Post(new ScriptUiEvent
        {
            WindowId = "menu1",
            ControlId = menu.Items[0].Id,
            EventName = "Click",
            Value = "第一项",
        });

        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, result.ExitCode);
        Assert.False(gui.WrongThread);
    }

    [Fact]
    public async Task AwAuiScriptUiHost_MarshalsAdvancedControlsAndMenuBar()
    {
        using var dispatcher = new FakeUiDispatcher();
        var dialogs = new FakeDialogPresenter(dispatcher.ThreadId);
        var gui = new FakeGuiPresenter(dispatcher.ThreadId);
        using var host = new AwAuiScriptUiHost(dispatcher, dialogs, gui);

        const string source = """
            bar := MenuBar()
            file := Menu()
            file.Add("打开", OnOpen, "Check")
            bar.Add("&文件", file)

            g := Gui("", "进阶宿主")
            g.AddText("w200 Selectable", "只读文本")
            lv := g.AddListView("w240 h100")
            lv.InsertCol(1, "名称")
            lv.Add("甲")
            lv.Add("Select", "乙")
            tv := g.AddTreeView("w240 h100")
            root := tv.Add("根")
            tv.Add("子", root, "Expand")
            g.AddText("vOut", "")
            g.MenuBar := bar
            lv.OnEvent("ItemSelect", OnSelect)
            g.OnEvent("Close", (*) => 0)
            g.Show()
            return "adv"

            OnSelect(ctrl, info) {
                global g
                g["Out"].Value := "lv:" . info . ":" . ctrl.Text
            }

            OnOpen(name, pos, menu) {
                global g
                g["Out"].Value := "menu:" . name . ":" . pos
            }
            """;

        var runtime = new KeyDeckScriptRuntime(new KeyDeckDatabase(_databaseDirectory), host);
        Task<ScriptResult> task = runtime.RunAsync(new ScriptRecord
        {
            Id = "script.adv",
            Name = "进阶宿主",
            Source = source,
        });

        WaitUntil(() => gui.TryGetSink("gui1", out _), "advanced gui window to be shown");
        ScriptUiWindowModel shown = Assert.Single(gui.ShownWindows);
        Assert.True(shown.Controls[0].Selectable);
        Assert.Equal(ScriptUiControlTypes.ListView, shown.Controls[1].Type);
        Assert.Equal(["名称"], shown.Controls[1].Columns);
        Assert.Equal(2, shown.Controls[1].Rows.Count);
        Assert.Equal(1, shown.Controls[1].SelectedIndex);
        Assert.Equal(ScriptUiControlTypes.TreeView, shown.Controls[2].Type);
        ScriptUiTreeNodeModel treeRoot = Assert.Single(shown.Controls[2].Nodes);
        Assert.True(Assert.Single(treeRoot.Children).Expanded);
        ScriptUiMenuModel menuBar = Assert.IsType<ScriptUiMenuModel>(shown.MenuBar);
        Assert.Equal("menubar1", menuBar.Id);
        ScriptUiMenuModel fileMenu = Assert.IsType<ScriptUiMenuModel>(menuBar.Items[0].Submenu);
        Assert.True(fileMenu.Items[0].IsChecked);

        gui.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "ListView1",
            EventName = "ItemSelect",
            Index = 0,
            Value = "1",
        });
        WaitUntil(
            () => gui.LatestSnapshot?.Controls.FirstOrDefault(control => control.Name == "Out")?.Text == "lv:1:甲",
            "ListView ItemSelect to reach the presenter");

        gui.Post(new ScriptUiEvent
        {
            WindowId = menuBar.Id,
            ControlId = fileMenu.Items[0].Id,
            EventName = "Click",
            Value = "打开",
        }, "gui1");
        WaitUntil(
            () => gui.LatestSnapshot?.Controls.FirstOrDefault(control => control.Name == "Out")?.Text == "menu:打开:1",
            "menu bar click to reach the presenter");

        gui.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Close" });
        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, result.ExitCode);
        Assert.False(gui.WrongThread);
        Assert.False(dialogs.WrongThread);
    }

    static void WaitUntil(Func<bool> condition, string what, int timeoutMs = 5000)
    {
        if (!SpinWait.SpinUntil(condition, timeoutMs))
            throw new TimeoutException($"Timed out waiting for {what}.");
    }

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

        public bool WrongThread { get; private set; }

        public Task<string> ShowMessageBoxAsync(ScriptMessageBoxRequest request, CancellationToken cancellationToken = default)
        {
            CheckThread();
            return Task.FromResult("OK");
        }

        public Task<string?> ShowInputBoxAsync(ScriptInputBoxRequest request, CancellationToken cancellationToken = default)
        {
            CheckThread();
            return Task.FromResult<string?>(null);
        }

        public Task<IReadOnlyList<string>> ShowFileSelectAsync(
            ScriptFileSelectRequest request,
            CancellationToken cancellationToken = default)
        {
            CheckThread();
            return Task.FromResult<IReadOnlyList<string>>([]);
        }

        public Task<string?> ShowFolderSelectAsync(
            ScriptFolderSelectRequest request,
            CancellationToken cancellationToken = default)
        {
            CheckThread();
            return Task.FromResult<string?>(null);
        }

        public void ShowToolTip(ScriptToolTipRequest request) => CheckThread();

        void CheckThread()
        {
            if (Environment.CurrentManagedThreadId != _uiThreadId)
                WrongThread = true;
        }
    }

    sealed class FakeGuiPresenter : IScriptGuiPresenter
    {
        readonly int _uiThreadId;
        readonly object _sync = new();
        readonly List<string> _calls = [];
        readonly List<ScriptUiWindowModel> _shown = [];
        readonly List<ScriptUiWindowModel> _updates = [];
        readonly List<string> _closedWindows = [];
        readonly List<ScriptUiMenuModel> _menus = [];
        readonly Dictionary<string, (int X, int Y)> _menuPositions = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Action<ScriptUiEvent>> _sinks = new(StringComparer.OrdinalIgnoreCase);

        public FakeGuiPresenter(int uiThreadId) => _uiThreadId = uiThreadId;

        public bool WrongThread { get; private set; }

        public ScriptUiWindowModel? LatestSnapshot { get; private set; }

        public IReadOnlyList<string> Calls
        {
            get
            {
                lock (_sync)
                {
                    return _calls.ToArray();
                }
            }
        }

        public IReadOnlyList<ScriptUiWindowModel> ShownWindows
        {
            get
            {
                lock (_sync)
                {
                    return _shown.ToArray();
                }
            }
        }

        public IReadOnlyList<string> ClosedWindows
        {
            get
            {
                lock (_sync)
                {
                    return _closedWindows.ToArray();
                }
            }
        }

        public IReadOnlyList<ScriptUiMenuModel> ShownMenus
        {
            get
            {
                lock (_sync)
                {
                    return _menus.ToArray();
                }
            }
        }

        public IReadOnlyDictionary<string, (int X, int Y)> MenuPositions
        {
            get
            {
                lock (_sync)
                {
                    return new Dictionary<string, (int X, int Y)>(_menuPositions, StringComparer.OrdinalIgnoreCase);
                }
            }
        }

        public bool TryGetSink(string id, out Action<ScriptUiEvent> sink)
        {
            lock (_sync)
            {
                if (_sinks.TryGetValue(id, out Action<ScriptUiEvent>? found))
                {
                    sink = found;
                    return true;
                }
            }
            sink = null!;
            return false;
        }

        public void Post(ScriptUiEvent e, string? sinkId = null)
        {
            Action<ScriptUiEvent>? sink;
            lock (_sync)
            {
                _sinks.TryGetValue(sinkId ?? e.WindowId, out sink);
            }
            sink?.Invoke(e);
        }

        public void ShowWindow(ScriptUiWindowModel window, Action<ScriptUiEvent> postEvent)
        {
            CheckThread();
            lock (_sync)
            {
                _calls.Add(window.Title);
                _shown.Add(window);
                _sinks[window.Id] = postEvent;
                LatestSnapshot = window;
            }
        }

        public void UpdateWindow(ScriptUiWindowModel window)
        {
            CheckThread();
            lock (_sync)
            {
                _calls.Add("update:" + window.Id);
                _updates.Add(window);
                LatestSnapshot = window;
            }
        }

        public void HideWindow(string windowId)
        {
            CheckThread();
            lock (_sync)
            {
                _calls.Add("hide:" + windowId);
            }
        }

        public void CloseWindow(string windowId)
        {
            CheckThread();
            lock (_sync)
            {
                _calls.Add("close:" + windowId);
                _closedWindows.Add(windowId);
            }
        }

        public void ShowMenu(ScriptUiMenuModel menu, int x, int y, Action<ScriptUiEvent> postEvent)
        {
            CheckThread();
            lock (_sync)
            {
                _calls.Add("menu:" + menu.Id);
                _menus.Add(menu);
                _menuPositions[menu.Id] = (x, y);
                _sinks[menu.Id] = postEvent;
            }
        }

        public void CloseMenu(string menuId)
        {
            CheckThread();
            lock (_sync)
            {
                _calls.Add("closemenu:" + menuId);
                _sinks.Remove(menuId);
            }
        }

        void CheckThread()
        {
            if (Environment.CurrentManagedThreadId != _uiThreadId)
                WrongThread = true;
        }
    }
}
