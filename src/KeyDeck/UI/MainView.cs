using AwAUI.Platform;
using AwAUI.UI;
using KeyDeck.Core.Apps;
using KeyDeck.Core.Configuration;
using KeyDeck.Core.Search;

namespace KeyDeck.UI;

public sealed class MainView : Component
{
    const int VisibleRows = 8;

    sealed record ResultItem(AppEntry Entry, string Title, string Subtitle);

    readonly State<LayoutMode> _layoutMode;
    readonly State<double> _splitRatio;
    readonly State<string> _hotkeyLabel = new("Alt+Space");
    readonly State<string> _query = new(string.Empty);
    readonly State<int> _selectedIndex = new(0);
    readonly State<string?> _errorMessage = new((string?)null);
    readonly State<IReadOnlyList<AppEntry>> _apps = new([]);
    readonly State<bool> _scanComplete = new(false);
    readonly State<bool> _pinned = new(false);
    readonly State<int> _inputReset = new(0);
    readonly Ref<Element> _searchRef = new();
    readonly AppIconCache _icons = new();
    readonly CLaunchPanel _claunch;

    IReadOnlyList<ResultItem> _results = [];
    int _topRow;
    char? _suppressInputChar;

    public MainView(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _layoutMode = new State<LayoutMode>(config.Layout.Mode);
        _splitRatio = new State<double>(config.Layout.ClampedSplitRatio);
        _claunch = new CLaunchPanel(config, _icons, RequestPanelSave, ShowError, OnPanelLaunched, FocusSearch);
    }

    public Action? HideRequested { get; set; }

    public Action<AppConfig>? SaveRequested { get; set; }

    public Action<bool>? PinnedChanged { get; set; }

    public void ApplyConfig(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _splitRatio.Value = config.Layout.ClampedSplitRatio;
        _layoutMode.Value = config.Layout.Mode;
        _claunch.ApplyConfig(config);
    }

    public void SetHotKeyLabel(string label) => _hotkeyLabel.Value = label;

    public void SetApps(IReadOnlyList<AppEntry> apps)
    {
        ArgumentNullException.ThrowIfNull(apps);
        _results = ComputeResults(_query.Value, apps);
        _topRow = 0;
        _selectedIndex.Value = 0;
        _apps.Value = apps;
        _scanComplete.Value = true;
    }

    public void FocusSearch() =>
        _searchRef.Current?.Focus(new FocusOptions { SelectText = true });

    protected override string? GlobalStyleSheet => KeyDeckStyles.Css;

    void RequestPanelSave(AppConfig config) => SaveRequested?.Invoke(config);

    void ShowError(string message) => _errorMessage.Value = string.IsNullOrEmpty(message) ? null : message;

    void OnPanelLaunched()
    {
        _errorMessage.Value = null;
        HideRequested?.Invoke();
    }

    void TogglePinned()
    {
        bool next = !_pinned.Peek();
        _pinned.Value = next;
        PinnedChanged?.Invoke(next);
    }

    protected override Node Build()
    {
        _ = _inputReset.Value;

        bool leftRight = _layoutMode.Value == LayoutMode.LeftRight;
        double ratio = _splitRatio.Value;
        string searchFlex = FormattableString.Invariant($"flex: {ratio:0.####} 1 0;");
        string claunchFlex = FormattableString.Invariant($"flex: {1d - ratio:0.####} 1 0;");

        string query = _query.Value;
        bool scanComplete = _scanComplete.Value;
        string? error = _errorMessage.Value;
        int selected = _selectedIndex.Value;
        bool pinned = _pinned.Value;

        var searchPaneChildren = new NodeList
        {
            new Div
            {
                Class = "brand-row",
                Children =
                [
                    new Text("KeyDeck") { Class = "brand" },
                    new Div
                    {
                        Class = "brand-actions",
                        Children =
                        [
                            new Div
                            {
                                Class = pinned ? "pin-toggle is-active" : "pin-toggle",
                                OnClick = _ => TogglePinned(),
                                Children = [new Text(pinned ? "已固定" : "固定") { Class = "pin-toggle-text" }],
                            },
                            new Text(_hotkeyLabel.Value) { Class = "hotkey-badge" },
                        ],
                    },
                ],
            },
            new Div
            {
                Class = "search-box",
                Children =
                [
                    new Input
                    {
                        Id = "keydeck-search",
                        Class = "search-input",
                        Placeholder = "搜索应用…",
                        Value = query,
                        OnInput = OnInput,
                        OnKeyDown = OnSearchKeyDown,
                        Ref = _searchRef,
                    },
                ],
            },
        };

        if (!string.IsNullOrEmpty(error))
        {
            searchPaneChildren.Add(new Div
            {
                Class = "error-toast",
                OnClick = _ => _errorMessage.Value = null,
                Children = [new Text(error) { Class = "error-text" }],
            });
        }

        searchPaneChildren.Add(BuildResults(query, scanComplete, selected));

        var searchPane = new Div
        {
            Class = "pane search-pane",
            Style = searchFlex,
            OnWheel = OnWheel,
            Children = searchPaneChildren,
        };

        var claunchPane = new Div
        {
            Class = "pane claunch-pane",
            Style = claunchFlex,
            Children = [_claunch],
        };

        return new Div
        {
            Id = "keydeck-root",
            Class = leftRight ? "shell layout-left-right" : "shell layout-top-bottom",
            OnKeyDown = OnKeyDown,
            Children = [searchPane, claunchPane],
        };
    }

    Node BuildResults(string query, bool scanComplete, int selected)
    {
        var results = new Div { Class = "results" };

        if (_results.Count == 0)
        {
            string title;
            string hint;
            if (!scanComplete)
            {
                title = "正在扫描应用…";
                hint = "读取开始菜单与启动项";
            }
            else if (string.IsNullOrWhiteSpace(query))
            {
                title = "未发现可启动的应用";
                hint = "开始菜单中暂无可用程序";
            }
            else
            {
                title = "没有匹配的应用";
                hint = "支持名称与首字母缩写匹配（如 vsc）";
            }

            results.Children =
            [
                new Div
                {
                    Class = "empty-state",
                    Children =
                    [
                        new Text(title) { Class = "empty-title" },
                        new Text(hint) { Class = "empty-hint" },
                    ],
                },
            ];
            return results;
        }

        int top = Math.Clamp(_topRow, 0, Math.Max(0, _results.Count - VisibleRows));
        int count = Math.Min(VisibleRows, _results.Count - top);

        for (int i = 0; i < count; i++)
        {
            int index = top + i;
            ResultItem item = _results[index];
            bool isSelected = index == selected;

            var iconSlot = new Div { Class = "result-icon" };
            if (_icons.Get(item.Entry) is { } icon)
            {
                iconSlot.Children = [new Image { Source = icon, Width = 28, Height = 28, Alt = item.Title }];
            }
            else
            {
                iconSlot.Class = "result-icon result-icon-fallback";
                iconSlot.Style = $"background-color: {IconFallback.ColorFor(item.Title)};";
                iconSlot.Children = [new Text(IconFallback.InitialOf(item.Title)) { Class = "result-initial" }];
            }

            results.Children.Add(new Div
            {
                Class = isSelected ? "result-row is-selected" : "result-row",
                OnClick = _ => LaunchAt(index, false),
                Children =
                [
                    iconSlot,
                    new Div
                    {
                        Class = "result-text",
                        Children =
                        [
                            new Text(item.Title) { Class = "result-title" },
                            new Text(item.Subtitle) { Class = "result-subtitle" },
                        ],
                    },
                ],
            });
        }

        return results;
    }

    void OnSearchKeyDown(KeyEvent e)
    {
        OnKeyDown(e);
        if (e.DefaultPrevented)
            e.StopPropagation();
    }

    void OnInput(InputEvent e)
    {
        string query = e.Value ?? string.Empty;
        string previous = _query.Peek();
        if (_suppressInputChar is { } suppressed)
        {
            _suppressInputChar = null;
            if (previous.Length == 0 && query.Length == 1 && query[0] == suppressed)
            {
                _inputReset.Value++;
                return;
            }
        }

        _results = ComputeResults(query, _apps.Value);
        _topRow = 0;
        _selectedIndex.Value = 0;
        _errorMessage.Value = null;
        _query.Value = query;
    }

    void OnKeyDown(KeyEvent e)
    {
        _suppressInputChar = null;
        bool queryEmpty = _query.Peek().Length == 0;
        if (_claunch.HandleKey(e, queryEmpty))
        {
            if (queryEmpty &&
                e.Key.Length == 1 &&
                e.Key[0] >= '1' && e.Key[0] <= '9' &&
                (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == 0)
            {
                _suppressInputChar = e.Key[0];
            }
            return;
        }

        switch (e.Key)
        {
            case "Escape":
                e.PreventDefault();
                if (_errorMessage.Value is not null)
                {
                    _errorMessage.Value = null;
                    return;
                }
                HideRequested?.Invoke();
                break;
            case "ArrowUp":
                e.PreventDefault();
                MoveSelection(-1);
                break;
            case "ArrowDown":
                e.PreventDefault();
                MoveSelection(1);
                break;
            case "PageUp":
                e.PreventDefault();
                MoveSelection(-VisibleRows);
                break;
            case "PageDown":
                e.PreventDefault();
                MoveSelection(VisibleRows);
                break;
            case "Enter":
                e.PreventDefault();
                bool runAsAdministrator = (e.Modifiers & KeyModifiers.Control) != 0;
                LaunchAt(_selectedIndex.Value, runAsAdministrator);
                break;
        }
    }

    void OnWheel(WheelEvent e)
    {
        if (_results.Count == 0) return;
        if (Math.Abs(e.DeltaY) < float.Epsilon) return;
        e.PreventDefault();
        MoveSelection(e.DeltaY > 0 ? 1 : -1);
    }

    void MoveSelection(int delta)
    {
        if (_results.Count == 0) return;

        int current = _selectedIndex.Peek();
        int next = Math.Clamp(current + delta, 0, _results.Count - 1);
        if (next == current) return;

        if (next < _topRow)
            _topRow = next;
        else if (next >= _topRow + VisibleRows)
            _topRow = next - VisibleRows + 1;

        _selectedIndex.Value = next;
    }

    void LaunchAt(int index, bool runAsAdministrator)
    {
        if ((uint)index >= (uint)_results.Count) return;

        ResultItem item = _results[index];
        try
        {
            AppLauncher.Launch(item.Entry, runAsAdministrator);
            _errorMessage.Value = null;
            HideRequested?.Invoke();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _errorMessage.Value = $"启动失败：{item.Title} — {ex.Message}";
        }
    }

    IReadOnlyList<ResultItem> ComputeResults(string query, IReadOnlyList<AppEntry> apps)
    {
        if (apps.Count == 0) return [];

        if (string.IsNullOrWhiteSpace(query))
        {
            var all = new ResultItem[apps.Count];
            for (int i = 0; i < apps.Count; i++)
            {
                AppEntry entry = apps[i];
                all[i] = new ResultItem(entry, entry.Name, SubtitleOf(entry));
            }
            return all;
        }

        IReadOnlyList<AppSearchHit> hits = AppSearch.Search(apps, query);
        if (hits.Count == 0) return [];

        var items = new ResultItem[hits.Count];
        for (int i = 0; i < hits.Count; i++)
        {
            AppEntry entry = hits[i].Entry;
            items[i] = new ResultItem(entry, entry.Name, SubtitleOf(entry));
        }
        return items;
    }

    static string SubtitleOf(AppEntry entry)
    {
        string path = !string.IsNullOrEmpty(entry.TargetPath) ? entry.TargetPath! : entry.SourcePath;
        string directory = Path.GetDirectoryName(path) ?? string.Empty;
        return directory;
    }
}
