using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Core.Apps;
using KeyDeck.Core.Configuration;
using KeyDeck.Core.Features;
using KeyDeck.Core.Search;
using KeyDeck.Panels;
using KeyDeck.Scripts;

namespace KeyDeck.UI;

public sealed class MainView : Component
{
    const int VisibleRows = 8;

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
    readonly State<int> _resultsVersion = new(0);
    readonly Ref<Element> _searchRef = new();
    readonly AppIconCache _icons = new();
    readonly FeatureRegistry _features;
    readonly IDispatcher? _dispatcher;
    readonly CLaunchPanel _claunch;

    IReadOnlyList<SearchResultItem> _results = [];
    IReadOnlyList<string> _resultArgs = [];
    int _topRow;
    char? _suppressInputChar;

    public MainView(
        AppConfig config,
        FeatureRegistry? features = null,
        IDispatcher? dispatcher = null,
        ScriptCatalog? scripts = null,
        Bitmap? appIcon = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        _layoutMode = new State<LayoutMode>(config.Layout.Mode);
        _splitRatio = new State<double>(config.Layout.ClampedSplitRatio);
        _features = features ?? KeyDeckFeatures.CreateRegistry();
        _dispatcher = dispatcher;
        var targetCatalog = new PanelTargetCatalog(_features, scripts);
        var panelDispatcher = new PanelItemDispatcher(
            targetCatalog,
            _features,
            scripts,
            OnPanelLaunched,
            ShowError,
            _dispatcher);
        _claunch = new CLaunchPanel(
            config,
            _icons,
            targetCatalog,
            panelDispatcher,
            RequestPanelSave,
            ShowError,
            FocusSearch,
            _dispatcher,
            appIcon);
        _features.GroupEnabledChanged += (_, _) => OnFeaturesChanged();
        _features.FeaturesChanged += OnFeaturesChanged;
    }

    void OnFeaturesChanged()
    {
        RefreshResults();
        _claunch.RefreshTargets();
    }

    public Action? HideRequested { get; set; }

    public Action<AppConfig>? SaveRequested { get; set; }

    public Action<bool>? PinnedChanged { get; set; }

    public Action? OpenSettingsRequested { get; set; }

    public Action? OpenScriptManagerRequested { get; set; }

    public Action? OpenAboutRequested { get; set; }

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
        _results = ComputeResults(_query.Value, apps, out _resultArgs);
        _topRow = 0;
        _selectedIndex.Value = 0;
        _apps.Value = apps;
        _scanComplete.Value = true;
        _resultsVersion.Value++;
    }

    public void RefreshResults()
    {
        _results = ComputeResults(_query.Value, _apps.Value, out _resultArgs);
        _topRow = 0;
        int selected = _results.Count == 0 ? 0 : Math.Clamp(_selectedIndex.Value, 0, _results.Count - 1);
        if (_selectedIndex.Value != selected)
            _selectedIndex.Value = selected;
        _resultsVersion.Value++;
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
        _ = _resultsVersion.Value;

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
                            Class = "pin-toggle",
                            AriaLabel = "脚本编辑器",
                            OnClick = _ => OpenScriptManagerRequested?.Invoke(),
                            Children = [new Text("\uE70F") { Class = "pin-toggle-icon" }],
                        },
                        new Div
                        {
                            Class = "pin-toggle",
                            AriaLabel = "设置",
                            OnClick = _ => OpenSettingsRequested?.Invoke(),
                            Children = [new Text("\uE713") { Class = "pin-toggle-icon" }],
                        },
                        new Div
                        {
                            Class = "pin-toggle",
                            AriaLabel = "关于",
                            OnClick = _ => OpenAboutRequested?.Invoke(),
                            Children = [new Text("\uE946") { Class = "pin-toggle-icon" }],
                        },
                        new Div
                        {
                            Class = pinned ? "pin-toggle is-active" : "pin-toggle",
                            AriaLabel = pinned ? "已固定" : "固定",
                            OnClick = _ => TogglePinned(),
                            Children = [new Text(pinned ? "\uE77A" : "\uE718") { Class = "pin-toggle-icon" }],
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
                title = "没有匹配的结果";
                hint = "支持应用、内置功能与脚本（如 设置 / vsc）";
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
            SearchResultItem item = _results[index];
            bool isSelected = index == selected;

            var iconSlot = new Div { Class = "result-icon" };
            if (item.App is not null && _icons.Get(item.App) is { } icon)
            {
                iconSlot.Children = [new Image { Source = icon, Width = 28, Height = 28, Alt = item.Title }];
            }
            else
            {
                string glyph = item.Feature is { Icon: { Length: > 0 } featureIcon }
                    ? featureIcon
                    : IconFallback.InitialOf(item.Title);
                iconSlot.Class = "result-icon result-icon-fallback";
                iconSlot.Style = $"background-color: {IconFallback.ColorFor(item.Title)};";
                iconSlot.Children = [new Text(glyph) { Class = "result-initial" }];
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
                    new Div
                    {
                        Class = $"result-badge kind-{SearchResultKinds.CssClassOf(item.Kind)}",
                        Children = [new Text(item.Badge) { Class = "result-badge-text" }],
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

        _results = ComputeResults(query, _apps.Value, out _resultArgs);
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

        SearchResultItem item = _results[index];
        if (item.Kind == SearchResultKind.App && item.App is { } app)
        {
            try
            {
                AppLauncher.Launch(app, runAsAdministrator);
                _errorMessage.Value = null;
                HideRequested?.Invoke();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _errorMessage.Value = $"启动失败：{item.Title} — {ex.Message}";
            }
            return;
        }

        if (item.Kind is SearchResultKind.Feature or SearchResultKind.Ai or SearchResultKind.Script)
        {
            string? featureId = item.ItemId;
            if (string.IsNullOrEmpty(featureId)) return;
            Task<bool> activation;
            try
            {
                activation = item.Kind == SearchResultKind.Script && _resultArgs.Count > 0
                    ? _features.ActivateAsync(featureId, _resultArgs)
                    : _features.ActivateAsync(featureId);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _errorMessage.Value = $"打开失败：{item.Title} — {ex.Message}";
                return;
            }
            _ = ObserveActivationAsync(activation, item.Title);
            return;
        }

        _errorMessage.Value = $"暂不支持打开：{item.Title}";
    }

    async Task ObserveActivationAsync(Task<bool> activation, string title)
    {
        try
        {
            bool activated = await activation.ConfigureAwait(false);
            RunOnUi(() =>
            {
                if (!activated)
                {
                    _errorMessage.Value = $"无法打开：{title}（相关功能分组已关闭）";
                    return;
                }
                _errorMessage.Value = null;
                HideRequested?.Invoke();
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() => _errorMessage.Value = $"打开失败：{title} — {ex.Message}");
        }
    }

    void RunOnUi(Action action)
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Post(action);
        else
            action();
    }

    IReadOnlyList<SearchResultItem> ComputeResults(
        string query,
        IReadOnlyList<AppEntry> apps,
        out IReadOnlyList<string> scriptArguments)
    {
        scriptArguments = [];
        if (string.IsNullOrWhiteSpace(query))
        {
            if (apps.Count == 0) return [];
            var all = new SearchResultItem[apps.Count];
            for (int i = 0; i < apps.Count; i++)
                all[i] = SearchResultItem.ForApp(apps[i]);
            return all;
        }

        IReadOnlyList<BuiltinFeature> features = _features.GetEnabledSearchFeatures();
        string searchText = query;
        if (SearchQueryParser.TryExtractScriptArguments(query, features, out string head, out IReadOnlyList<string> args))
        {
            searchText = head;
            scriptArguments = args;
        }
        return UnifiedSearch.Search(apps, features, searchText, _features.GetGroupName);
    }
}
