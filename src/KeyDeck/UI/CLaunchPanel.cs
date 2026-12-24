using System.Diagnostics;
using AwAUI;
using AwAUI.Controls;
using AwAUI.Controls.Primitives;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Core.Apps;
using KeyDeck.Core.Configuration;
using KeyDeck.Core.Search;

namespace KeyDeck.UI;

internal sealed class CLaunchPanel : Component
{
    enum EditorKind
    {
        None,
        Tab,
        Grid,
        Cell,
        Selector,
    }

    enum SelectorEntryKind
    {
        BrowseFile,
        BrowseFolder,
        Target,
    }

    sealed record SelectorEntry(
        SelectorEntryKind Kind,
        string Title,
        string Subtitle,
        string Badge,
        string Glyph,
        PanelTarget? Target);

    readonly AppIconCache _icons;
    readonly IPanelTargetCatalog _targetCatalog;
    readonly IPanelItemDispatcher _dispatcher;
    readonly IDispatcher? _uiDispatcher;
    readonly Action<AppConfig> _requestSave;
    readonly Action<string> _showError;
    readonly Action _focusSearch;
    readonly Bitmap? _appIcon;
    readonly List<CellPropertiesWindow> _propertyWindows = [];

    AppConfig _config;

    readonly State<int> _revision = new(0);
    readonly State<int> _activeTab;
    readonly State<EditorKind> _editorKind = new(EditorKind.None);
    readonly State<int> _editTabIndex = new(-1);
    readonly State<string> _editName = new(string.Empty);
    readonly State<string> _editPath = new(string.Empty);
    readonly State<string> _editColumns = new(string.Empty);
    readonly State<string> _editRows = new(string.Empty);
    readonly State<string?> _editError = new((string?)null);
    readonly State<int> _editorToken = new(0);
    readonly Ref<Element> _editFirstFieldRef = new();
    readonly State<string> _selectorQuery = new(string.Empty);
    readonly State<int> _selectorIndex = new(0);
    readonly State<string?> _selectorError = new((string?)null);
    readonly Ref<Element> _selectorSearchRef = new();

    public CLaunchPanel(
        AppConfig config,
        AppIconCache icons,
        IPanelTargetCatalog targetCatalog,
        IPanelItemDispatcher dispatcher,
        Action<AppConfig> requestSave,
        Action<string> showError,
        Action focusSearch,
        IDispatcher? uiDispatcher = null,
        Bitmap? appIcon = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _targetCatalog = targetCatalog ?? throw new ArgumentNullException(nameof(targetCatalog));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _uiDispatcher = uiDispatcher;
        _requestSave = requestSave ?? throw new ArgumentNullException(nameof(requestSave));
        _showError = showError ?? throw new ArgumentNullException(nameof(showError));
        _focusSearch = focusSearch ?? throw new ArgumentNullException(nameof(focusSearch));
        _appIcon = appIcon;
        _activeTab = new State<int>(_config.Panel.ActiveIndex);
    }

    public void RefreshTargets() => _revision.Value++;

    public void ApplyConfig(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        foreach (CellPropertiesWindow window in _propertyWindows)
            window.Close();
        _propertyWindows.Clear();
        _config = config;
        _editError.Value = null;
        _editorKind.Value = EditorKind.None;
        _editTabIndex.Value = -1;
        ResetSelectorState();
        _activeTab.Value = config.Panel.ActiveIndex;
        _revision.Value++;
    }

    public bool HandleKey(KeyEvent e, bool queryEmpty)
    {
        EditorKind currentKind = _editorKind.Peek();
        if (currentKind == EditorKind.Selector)
        {
            switch (e.Key)
            {
                case "Escape":
                    e.PreventDefault();
                    CloseSelector();
                    return true;
                case "Enter":
                    e.PreventDefault();
                    CommitSelector();
                    return true;
                case "ArrowUp":
                    e.PreventDefault();
                    MoveSelector(-1);
                    return true;
                case "ArrowDown":
                    e.PreventDefault();
                    MoveSelector(1);
                    return true;
                case "Tab":
                case "PageUp":
                case "PageDown":
                    e.PreventDefault();
                    return true;
                default:
                    return false;
            }
        }

        if (currentKind != EditorKind.None)
        {
            switch (e.Key)
            {
                case "Escape":
                    e.PreventDefault();
                    CancelEditor();
                    return true;
                case "Enter":
                    e.PreventDefault();
                    CommitEditor();
                    return true;
                case "Tab":
                case "PageUp":
                case "PageDown":
                    e.PreventDefault();
                    return true;
                case "ArrowUp":
                case "ArrowDown":
                case "ArrowLeft":
                case "ArrowRight":
                    return true;
                default:
                    return false;
            }
        }

        bool ctrl = (e.Modifiers & KeyModifiers.Control) != 0;
        if (e.Key == "Tab")
        {
            e.PreventDefault();
            if (_config.Panel.Tabs.Count > 1)
            {
                int direction = (e.Modifiers & KeyModifiers.Shift) != 0 ? -1 : 1;
                CycleTab(direction);
            }
            return true;
        }

        if (ctrl && TryParseDigit(e.Key, out int digitIndex))
        {
            e.PreventDefault();
            SelectTab(digitIndex);
            return true;
        }

        if (queryEmpty &&
            !ctrl &&
            (e.Modifiers & KeyModifiers.Alt) == 0 &&
            TryParseDigit(e.Key, out int slot))
        {
            PanelTab? tab = _config.Panel.ActiveTab;
            if (tab is not null && slot < tab.Items.Count)
            {
                e.PreventDefault();
                LaunchItem(tab.Items[slot]);
                return true;
            }
        }

        return false;
    }

    protected override Node Build()
    {
        _ = _revision.Value;
        int token = _editorToken.Value;
        UseEffect(() =>
        {
            EditorKind current = _editorKind.Peek();
            if (current == EditorKind.Selector)
                _selectorSearchRef.Current?.Focus(new FocusOptions { SelectText = true });
            else if (current != EditorKind.None)
                _editFirstFieldRef.Current?.Focus(new FocusOptions { SelectText = true });
            return null;
        }, token);

        int active = Math.Clamp(_activeTab.Value, 0, Math.Max(0, _config.Panel.Tabs.Count - 1));
        EditorKind kind = _editorKind.Value;

        var tabs = new Div { Class = "claunch-tabs" };
        for (int i = 0; i < _config.Panel.Tabs.Count; i++)
        {
            int index = i;
            PanelTab tab = _config.Panel.Tabs[i];
            tabs.Children.Add(new Div
            {
                Class = i == active ? "claunch-tab is-active" : "claunch-tab",
                OnClick = _ => SelectTab(index),
                OnPointerDown = e =>
                {
                    if ((e.Button & PointerButtons.Right) != 0)
                        OpenTabEditor(index);
                },
                Children = [new Text(tab.Name) { Class = "claunch-tab-label" }],
            });
        }

        tabs.Children.Add(new Div
        {
            Class = "claunch-tab-add",
            OnClick = _ => AddTabAndEdit(),
            Children = [new Text("+") { Class = "claunch-tab-add-text" }],
        });
        tabs.Children.Add(new Div
        {
            Class = "claunch-grid-size",
            OnClick = _ => OpenGridEditor(),
            Children = [new Text($"{_config.Panel.ClampedColumns}×{_config.Panel.ClampedRows}") { Class = "claunch-grid-size-text" }],
        });

        Node body = kind switch
        {
            EditorKind.Tab => BuildTabEditor(),
            EditorKind.Grid => BuildGridEditor(),
            EditorKind.Cell => BuildCellEditor(),
            EditorKind.Selector => BuildSelector(),
            _ => BuildGrid(active),
        };

        return new Div
        {
            Class = "claunch-root",
            OnWheel = OnPanelWheel,
            OnDragEnter = OnDragOver,
            OnDragOver = OnDragOver,
            OnDrop = OnDrop,
            Children = [tabs, body],
        };
    }

    Node BuildGrid(int active)
    {
        int columns = _config.Panel.ClampedColumns;
        int rows = _config.Panel.ClampedRows;
        bool compact = _config.Layout.Mode == LayoutMode.TopBottom ? rows >= 3 : rows >= 6;
        int iconSize = compact ? 24 : 36;
        string gridStyle = FormattableString.Invariant(
            $"grid-template-columns: repeat({columns}, minmax(0, 1fr)); grid-template-rows: repeat({rows}, minmax(0, 1fr));");
        var grid = new Div { Class = compact ? "claunch-grid is-compact" : "claunch-grid", Style = gridStyle };

        PanelTab? tab = active >= 0 && active < _config.Panel.Tabs.Count ? _config.Panel.Tabs[active] : null;
        int capacity = columns * rows;
        for (int i = 0; i < capacity; i++)
        {
            ShortcutItem? item = tab is not null && i < tab.Items.Count ? tab.Items[i] : null;
            if (item is null)
            {
                grid.Children.Add(new Div
                {
                    Class = "claunch-cell is-empty",
                    OnClick = _ => OpenSelector(),
                    OnPointerDown = e =>
                    {
                        if ((e.Button & PointerButtons.Right) != 0)
                            OpenNewCellEditor();
                    },
                    Children =
                    [
                        new Div { Class = "icon-placeholder" },
                        new Div { Class = "label-placeholder" },
                    ],
                });
                continue;
            }

            int itemIndex = i;
            ShortcutItem captured = item;
            var cellChildren = new NodeList();
            bool isApp = captured.Kind == PanelItemKind.App;
            PanelTarget? target = null;
            string? unavailableReason = null;
            bool available = true;
            if (!isApp)
                available = _targetCatalog.TryResolve(captured, out target, out unavailableReason);

            string displayName = ResolveDisplayName(captured, target);
            if (isApp)
            {
                ImageSource? icon = _icons.Get(captured.ToAppEntry());
                if (icon is not null)
                {
                    cellChildren.Add(new Image { Source = icon, Width = iconSize, Height = iconSize, Alt = displayName });
                }
                else
                {
                    cellChildren.Add(new Div
                    {
                        Class = "claunch-icon-fallback",
                        Style = $"background-color: {IconFallback.ColorFor(displayName)};",
                        Children = [new Text(IconFallback.InitialOf(displayName)) { Class = "claunch-initial" }],
                    });
                }
            }
            else
            {
                string glyph = target is { Glyph.Length: > 0 } ? target.Glyph! : IconFallback.InitialOf(displayName);
                cellChildren.Add(new Div
                {
                    Class = "claunch-icon-fallback",
                    Style = $"background-color: {IconFallback.ColorFor(displayName)};",
                    Children = [new Text(glyph) { Class = "claunch-initial" }],
                });
                cellChildren.Add(new Div
                {
                    Class = captured.Kind == PanelItemKind.Script
                        ? "claunch-cell-badge is-script"
                        : "claunch-cell-badge",
                    Children =
                    [
                        new Text(captured.Kind == PanelItemKind.Script ? "脚本" : "功能")
                        {
                            Class = "claunch-cell-badge-text",
                        },
                    ],
                });
            }
            cellChildren.Add(new Text(displayName) { Class = "claunch-cell-title" });

            string cellClass = "claunch-cell is-filled";
            if (!available)
                cellClass += " is-unavailable";

            Node cell = new Div
            {
                Class = cellClass,
                OnClick = _ => LaunchItem(captured),
                Children = cellChildren,
            };
            grid.Children.Add(BuildCellContextMenu(itemIndex, captured, cell));
        }

        return new Div
        {
            Class = "claunch-body",
            Children = [grid],
        };
    }

    Node BuildCellContextMenu(int itemIndex, ShortcutItem item, Node cell)
    {
        bool isApp = item.Kind == PanelItemKind.App;
        string? tooltip = string.IsNullOrWhiteSpace(item.ToolTip) ? null : item.ToolTip.Trim();
        Node inner = tooltip is null
            ? cell
            : new ToolTip
            {
                Content = new Text(tooltip) { Class = "claunch-tooltip-text" },
                Children = [cell],
                Side = Side.Top,
                ShowDelay = 400,
            };
        var slot = new Div
        {
            Class = "claunch-cell-slot",
            Children = [inner],
        };
        return new ContextMenu
        {
            ZOrder = 1000,
            Children = [slot],
            Items =
            [
                new MenuItem
                {
                    Header = "打开所在文件夹",
                    IsEnabled = isApp,
                    OnClick = _ => OpenContainingFolder(item),
                },
                new MenuItem
                {
                    Header = "使用管理员启动",
                    IsEnabled = isApp,
                    OnClick = _ => _dispatcher.LaunchAsAdministrator(item),
                },
                new MenuItem
                {
                    Header = "删除",
                    OnClick = _ => DeleteCell(itemIndex),
                },
                new MenuItem
                {
                    Header = "属性",
                    OnClick = _ => OpenCellProperties(itemIndex, item),
                },
            ],
        };
    }

    Node BuildTabEditor()
    {
        _ = _editTabIndex.Value;
        var fields = new NodeList
        {
            BuildField("分组名称", new Input
            {
                Id = "keydeck-panel-name",
                Class = "panel-input",
                Placeholder = "输入分组名称",
                Value = _editName.Value,
                Ref = _editFirstFieldRef,
                OnInput = e =>
                {
                    _editName.Value = e.Value ?? string.Empty;
                    _editError.Value = null;
                },
            }),
        };

        var actions = new NodeList
        {
            PanelButton("保存", "is-primary", SaveTabEditor),
        };
        if (_config.Panel.Tabs.Count > 1)
            actions.Add(PanelButton("删除分组", "is-danger", DeleteTabEditor));
        actions.Add(PanelButton("取消", string.Empty, CancelEditor));

        return BuildEditor("编辑分组", fields, actions, _editError.Value);
    }

    Node BuildGridEditor()
    {
        var fields = new NodeList
        {
            BuildField("列数（1 - 9）", new Input
            {
                Id = "keydeck-panel-cols",
                Class = "panel-input",
                Placeholder = "5",
                Value = _editColumns.Value,
                Ref = _editFirstFieldRef,
                OnInput = e =>
                {
                    _editColumns.Value = e.Value ?? string.Empty;
                    _editError.Value = null;
                },
            }),
            BuildField("行数（1 - 6）", new Input
            {
                Id = "keydeck-panel-rows",
                Class = "panel-input",
                Placeholder = "4",
                Value = _editRows.Value,
                OnInput = e =>
                {
                    _editRows.Value = e.Value ?? string.Empty;
                    _editError.Value = null;
                },
            }),
        };

        var actions = new NodeList
        {
            PanelButton("保存", "is-primary", SaveGridEditor),
            PanelButton("取消", string.Empty, CancelEditor),
        };

        return BuildEditor("网格布局", fields, actions, _editError.Value);
    }

    Node BuildCellEditor()
    {
        var fields = new NodeList
        {
            BuildField("名称", new Input
            {
                Id = "keydeck-panel-name",
                Class = "panel-input",
                Placeholder = "留空则使用文件名",
                Value = _editName.Value,
                Ref = _editFirstFieldRef,
                OnInput = e =>
                {
                    _editName.Value = e.Value ?? string.Empty;
                    _editError.Value = null;
                },
            }),
            BuildField("路径", new Input
            {
                Id = "keydeck-panel-path",
                Class = "panel-input",
                Placeholder = @"C:\Program Files\App\app.exe 或文件夹",
                Value = _editPath.Value,
                OnInput = e =>
                {
                    _editPath.Value = e.Value ?? string.Empty;
                    _editError.Value = null;
                },
            }),
        };

        var actions = new NodeList
        {
            PanelButton("保存", "is-primary", SaveCellEditor),
            PanelButton("取消", string.Empty, CancelEditor),
        };

        return BuildEditor("添加格子", fields, actions, _editError.Value);
    }

    Node BuildSelector()
    {
        _ = _selectorQuery.Value;
        _ = _selectorIndex.Value;
        string? error = _selectorError.Value;
        string tabName = _config.Panel.ActiveTab?.Name ?? "当前分组";
        List<SelectorEntry> entries = BuildSelectorEntries();
        int selected = entries.Count == 0 ? -1 : Math.Clamp(_selectorIndex.Value, 0, entries.Count - 1);

        var list = new Div { Class = "panel-selector-list-inner" };
        if (entries.Count == 0)
        {
            list.Children.Add(new Div
            {
                Class = "panel-selector-empty",
                Children = [new Text("没有匹配的功能或脚本") { Class = "panel-selector-empty-text" }],
            });
        }
        else
        {
            for (int i = 0; i < entries.Count; i++)
            {
                int entryIndex = i;
                SelectorEntry entry = entries[i];
                var rowChildren = new NodeList
                {
                    new Div
                    {
                        Class = "panel-selector-glyph",
                        Style = $"background-color: {IconFallback.ColorFor(entry.Title)};",
                        Children = [new Text(entry.Glyph) { Class = "panel-selector-glyph-text" }],
                    },
                    new Div
                    {
                        Class = "panel-selector-text",
                        Children =
                        [
                            new Text(entry.Title) { Class = "panel-selector-title" },
                            new Text(entry.Subtitle) { Class = "panel-selector-subtitle" },
                        ],
                    },
                };
                if (!string.IsNullOrEmpty(entry.Badge))
                {
                    string badgeClass = entry.Badge == "脚本"
                        ? "panel-selector-badge is-script"
                        : "panel-selector-badge";
                    rowChildren.Add(new Div
                    {
                        Class = badgeClass,
                        Children = [new Text(entry.Badge) { Class = "panel-selector-badge-text" }],
                    });
                }

                list.Children.Add(new Div
                {
                    Class = i == selected ? "panel-selector-row is-selected" : "panel-selector-row",
                    OnClick = _ =>
                    {
                        _selectorIndex.Value = entryIndex;
                        ActivateSelectorEntry(entry);
                    },
                    Children = rowChildren,
                });
            }
        }

        var children = new NodeList
        {
            new Text($"添加到「{tabName}」") { Class = "panel-editor-title" },
            new Input
            {
                Id = "keydeck-panel-selector",
                Class = "panel-input",
                Placeholder = "搜索功能、脚本…",
                Value = _selectorQuery.Value,
                Ref = _selectorSearchRef,
                OnInput = e =>
                {
                    _selectorQuery.Value = e.Value ?? string.Empty;
                    _selectorIndex.Value = 0;
                    _selectorError.Value = null;
                },
            },
        };
        if (!string.IsNullOrEmpty(error))
            children.Add(new Text(error) { Class = "panel-editor-error" });
        children.Add(new ScrollViewer
        {
            Class = "panel-selector-list",
            VerticalScroll = true,
            HorizontalScroll = false,
            Content = list,
        });
        children.Add(new Text("↑↓ 选择 · Enter 添加 · Esc 取消") { Class = "panel-selector-mode" });

        return new Div { Class = "panel-editor panel-selector", Children = children };
    }

    static Div BuildField(string label, Input input) => new()
    {
        Class = "panel-field",
        Children =
        [
            new Text(label) { Class = "panel-field-label" },
            input,
        ],
    };

    static Div PanelButton(string label, string extraClass, Action onClick) => new()
    {
        Class = string.IsNullOrEmpty(extraClass) ? "panel-btn" : $"panel-btn {extraClass}",
        OnClick = _ => onClick(),
        Children = [new Text(label) { Class = "panel-btn-text" }],
    };

    static Div BuildEditor(string title, NodeList fields, NodeList actions, string? error)
    {
        var children = new NodeList
        {
            new Text(title) { Class = "panel-editor-title" },
        };
        foreach (Node field in fields)
            children.Add(field);
        if (!string.IsNullOrEmpty(error))
            children.Add(new Text(error) { Class = "panel-editor-error" });
        children.Add(new Div { Class = "panel-actions", Children = actions });

        return new Div { Class = "panel-editor", Children = children };
    }

    void OnPanelWheel(WheelEvent e)
    {
        if (_editorKind.Peek() != EditorKind.None) return;
        if (_config.Panel.Tabs.Count <= 1) return;
        if (Math.Abs(e.DeltaY) < float.Epsilon) return;
        e.PreventDefault();
        CycleTab(e.DeltaY > 0 ? 1 : -1);
    }

    void OnDragOver(DragEvent e)
    {
        e.Effect = _editorKind.Peek() == EditorKind.None && CanAcceptDrop(e.Data)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    void OnDrop(DragEvent e)
    {
        if (_editorKind.Peek() != EditorKind.None)
        {
            e.Effect = DragDropEffects.None;
            return;
        }

        List<string> paths = CollectDropPaths(e.Data);
        if (paths.Count == 0)
        {
            e.Effect = DragDropEffects.None;
            return;
        }

        AddDroppedPaths(paths);
        e.Effect = DragDropEffects.Copy;
    }

    static bool CanAcceptDrop(DataTransfer data) => CollectDropPaths(data).Count > 0;

    static List<string> CollectDropPaths(DataTransfer data)
    {
        var paths = new List<string>();
        foreach (StorageFile file in data.Files)
            AddPath(paths, file.Path);
        foreach (Uri uri in data.Uris)
        {
            if (uri.IsFile)
                AddPath(paths, uri.LocalPath);
        }
        return paths;
    }

    static void AddPath(List<string> paths, string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string trimmed = path.Trim();
        if (!paths.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            paths.Add(trimmed);
    }

    void AddDroppedPaths(List<string> paths)
    {
        int added = 0;
        bool full = false;
        foreach (string path in paths)
        {
            if (!ShortcutItemFactory.TryCreateFromPath(path, out ShortcutItem? item) || item is null)
                continue;
            if (!_config.Panel.TryAddItem(item))
            {
                full = true;
                break;
            }
            added++;
        }

        if (added > 0)
        {
            CommitChange();
            _showError(string.Empty);
        }

        if (full)
            _showError($"当前分组已满（最多 {_config.Panel.Capacity} 格）");
        else if (added == 0)
            _showError("仅支持拖入已存在的文件、文件夹或快捷方式");
    }

    void LaunchItem(ShortcutItem item)
    {
        _dispatcher.Launch(item);
    }

    void CommitEditor()
    {
        switch (_editorKind.Peek())
        {
            case EditorKind.Tab:
                SaveTabEditor();
                break;
            case EditorKind.Grid:
                SaveGridEditor();
                break;
            case EditorKind.Cell:
                SaveCellEditor();
                break;
            case EditorKind.Selector:
                CommitSelector();
                break;
        }
    }

    void SaveTabEditor()
    {
        string name = _editName.Peek().Trim();
        if (name.Length == 0)
        {
            _editError.Value = "分组名称不能为空";
            return;
        }
        if (!_config.Panel.RenameTab(_editTabIndex.Peek(), name))
        {
            _editError.Value = "无法修改该分组";
            return;
        }
        CommitChange();
        CloseEditor();
    }

    void DeleteTabEditor()
    {
        if (!_config.Panel.RemoveTab(_editTabIndex.Peek()))
        {
            _editError.Value = "至少保留一个分组";
            return;
        }
        _activeTab.Value = _config.Panel.ActiveIndex;
        CommitChange();
        CloseEditor();
    }

    void SaveGridEditor()
    {
        if (!int.TryParse(_editColumns.Peek().Trim(), out int columns) ||
            columns < PanelConfig.MinColumns || columns > PanelConfig.MaxColumns)
        {
            _editError.Value = $"列数需为 {PanelConfig.MinColumns} - {PanelConfig.MaxColumns} 的整数";
            return;
        }
        if (!int.TryParse(_editRows.Peek().Trim(), out int rows) ||
            rows < PanelConfig.MinRows || rows > PanelConfig.MaxRows)
        {
            _editError.Value = $"行数需为 {PanelConfig.MinRows} - {PanelConfig.MaxRows} 的整数";
            return;
        }

        _config.Panel.Columns = columns;
        _config.Panel.Rows = rows;
        CommitChange();
        CloseEditor();
    }

    void SaveCellEditor()
    {
        string rawPath = _editPath.Peek().Trim().Trim('"').Trim();
        if (rawPath.Length == 0)
        {
            _editError.Value = "路径不能为空";
            return;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(rawPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            _editError.Value = "路径格式无效";
            return;
        }

        if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
        {
            _editError.Value = "路径不存在";
            return;
        }

        if (!ShortcutItemFactory.TryCreateFromPath(fullPath, out ShortcutItem? created) || created is null)
        {
            _editError.Value = "无法解析该路径";
            return;
        }

        string name = _editName.Peek().Trim();
        if (name.Length > 0)
            created.Name = name;

        if (!_config.Panel.TryAddItem(created))
        {
            _editError.Value = $"当前分组已满（最多 {_config.Panel.Capacity} 格）";
            return;
        }

        CommitChange();
        CloseEditor();
    }

    void CancelEditor()
    {
        CloseEditor();
    }

    void CloseEditor()
    {
        _editError.Value = null;
        _editorKind.Value = EditorKind.None;
        _editTabIndex.Value = -1;
        ResetSelectorState();
        _focusSearch();
    }

    void CommitChange()
    {
        _config.Panel.Normalize();
        _revision.Value++;
        _requestSave(_config);
    }

    void SelectTab(int index)
    {
        var tabs = _config.Panel.Tabs;
        if (tabs.Count == 0) return;
        int clamped = Math.Clamp(index, 0, tabs.Count - 1);
        bool editing = _editorKind.Peek() != EditorKind.None;
        bool changed = _config.Panel.ActiveTabIndex != clamped || _activeTab.Peek() != clamped;
        _config.Panel.ActiveTabIndex = clamped;
        if (editing)
        {
            _editError.Value = null;
            _editorKind.Value = EditorKind.None;
            _editTabIndex.Value = -1;
            ResetSelectorState();
            _focusSearch();
        }
        if (changed || editing)
        {
            _activeTab.Value = clamped;
            if (changed)
                _requestSave(_config);
        }
    }

    void CycleTab(int delta)
    {
        int count = _config.Panel.Tabs.Count;
        if (count <= 1) return;
        int current = Math.Clamp(_config.Panel.ActiveTabIndex, 0, count - 1);
        int next = ((current + delta) % count + count) % count;
        SelectTab(next);
    }

    void AddTabAndEdit()
    {
        PanelTab added = _config.Panel.AddTab();
        int index = _config.Panel.Tabs.Count - 1;
        _activeTab.Value = index;
        CommitChange();
        OpenTabEditor(index);
    }

    void OpenTabEditor(int index)
    {
        if (index < 0 || index >= _config.Panel.Tabs.Count) return;
        _editTabIndex.Value = index;
        _editName.Value = _config.Panel.Tabs[index].Name;
        _editError.Value = null;
        _editorKind.Value = EditorKind.Tab;
        _editorToken.Value++;
    }

    void OpenNewCellEditor()
    {
        if (_config.Panel.ActiveTab is null) return;
        if (_config.Panel.ActiveTab.Items.Count >= _config.Panel.Capacity)
        {
            _showError($"当前分组已满（最多 {_config.Panel.Capacity} 格）");
            return;
        }
        _editName.Value = string.Empty;
        _editPath.Value = string.Empty;
        _editError.Value = null;
        _editorKind.Value = EditorKind.Cell;
        _editorToken.Value++;
    }

    void OpenContainingFolder(ShortcutItem item)
    {
        if (!PanelItemActions.TryCreateOpenFolderStartInfo(item, out ProcessStartInfo? info, out string? error) ||
            info is null)
        {
            _showError(error ?? "无法打开所在文件夹");
            return;
        }
        try
        {
            Process.Start(info);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _showError($"无法打开所在文件夹：{ex.Message}");
        }
    }

    void DeleteCell(int index)
    {
        if (!_config.Panel.RemoveItem(index))
        {
            _showError("无法删除该格子");
            return;
        }
        CommitChange();
        _showError(string.Empty);
    }

    void OpenCellProperties(int index, ShortcutItem item)
    {
        PanelTab? tab = _config.Panel.ActiveTab;
        if (tab is null || index < 0 || index >= tab.Items.Count) return;

        PanelTarget? target = null;
        string? resolvedName = null;
        string? unavailableReason = null;
        if (item.Kind != PanelItemKind.App)
        {
            if (_targetCatalog.TryResolve(item, out target, out string? reason) && target is not null)
                resolvedName = target.Name;
            else
                unavailableReason = reason ?? "目标不存在";
        }

        _propertyWindows.RemoveAll(window => window.IsClosed);
        var dialog = new CellPropertiesWindow(
            item,
            target,
            resolvedName,
            unavailableReason,
            _icons.GetByPath,
            updated => ApplyCellProperties(tab, index, updated),
            _appIcon,
            _uiDispatcher);
        _propertyWindows.Add(dialog);
        dialog.Show();
    }

    void ApplyCellProperties(PanelTab tab, int index, ShortcutItem updated)
    {
        if (index < 0 || index >= tab.Items.Count)
        {
            _showError("无法更新该格子");
            return;
        }
        tab.Items[index] = updated;
        CommitChange();
        _showError(string.Empty);
    }

    void OpenSelector()
    {
        PanelTab? tab = _config.Panel.ActiveTab;
        if (tab is null) return;
        if (tab.Items.Count >= _config.Panel.Capacity)
        {
            _showError($"当前分组已满（最多 {_config.Panel.Capacity} 格）");
            return;
        }
        OpenSelectorCore();
    }

    void OpenSelectorCore()
    {
        _selectorQuery.Value = string.Empty;
        _selectorIndex.Value = 0;
        _selectorError.Value = null;
        _editError.Value = null;
        _editorKind.Value = EditorKind.Selector;
        _editorToken.Value++;
    }

    void CloseSelector()
    {
        _editorKind.Value = EditorKind.None;
        _editTabIndex.Value = -1;
        ResetSelectorState();
        _focusSearch();
    }

    void ResetSelectorState()
    {
        _selectorQuery.Value = string.Empty;
        _selectorIndex.Value = 0;
        _selectorError.Value = null;
    }

    List<SelectorEntry> BuildSelectorEntries()
    {
        string query = _selectorQuery.Peek().Trim();
        var entries = new List<SelectorEntry>();

        if (MatchesSelectorQuery(query, "浏览文件…", "选择 exe / lnk / bat / cmd 或其他文件", "浏览 文件 file browse"))
        {
            entries.Add(new SelectorEntry(
                SelectorEntryKind.BrowseFile,
                "浏览文件…",
                "选择 exe / lnk / bat / cmd 或其他文件",
                string.Empty,
                "文",
                null));
        }
        if (MatchesSelectorQuery(query, "浏览文件夹…", "选择文件夹", "浏览 文件夹 folder browse"))
        {
            entries.Add(new SelectorEntry(
                SelectorEntryKind.BrowseFolder,
                "浏览文件夹…",
                "选择文件夹",
                string.Empty,
                "夹",
                null));
        }

        IReadOnlyList<PanelTarget> targets = PanelTargetFilter.Filter(_targetCatalog.ListTargets(), query);
        foreach (PanelTarget target in targets)
        {
            string badge = target.Kind == PanelItemKind.Script ? "脚本" : "功能";
            string glyph = !string.IsNullOrWhiteSpace(target.Glyph)
                ? target.Glyph!
                : IconFallback.InitialOf(target.Name);
            entries.Add(new SelectorEntry(
                SelectorEntryKind.Target,
                target.Name,
                FormatTargetSubtitle(target),
                badge,
                glyph,
                target));
        }

        return entries;
    }

    static string FormatTargetSubtitle(PanelTarget target)
    {
        if (!string.IsNullOrWhiteSpace(target.GroupName) && !string.IsNullOrWhiteSpace(target.Description))
            return $"{target.GroupName} · {target.Description}";
        if (!string.IsNullOrWhiteSpace(target.Description))
            return target.Description!;
        return target.GroupName ?? string.Empty;
    }

    static bool MatchesSelectorQuery(string query, params string?[] candidates)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        var matcher = new StringMatcher();
        foreach (string? candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && matcher.FuzzyMatch(query, candidate).Success)
                return true;
        }
        return false;
    }

    void MoveSelector(int delta)
    {
        List<SelectorEntry> entries = BuildSelectorEntries();
        if (entries.Count == 0) return;
        int current = Math.Clamp(_selectorIndex.Peek(), 0, entries.Count - 1);
        int next = Math.Clamp(current + delta, 0, entries.Count - 1);
        if (next != current)
            _selectorIndex.Value = next;
    }

    void CommitSelector()
    {
        List<SelectorEntry> entries = BuildSelectorEntries();
        if (entries.Count == 0) return;
        int index = Math.Clamp(_selectorIndex.Peek(), 0, entries.Count - 1);
        ActivateSelectorEntry(entries[index]);
    }

    void ActivateSelectorEntry(SelectorEntry entry)
    {
        switch (entry.Kind)
        {
            case SelectorEntryKind.BrowseFile:
                _ = BrowseFileAsync();
                break;
            case SelectorEntryKind.BrowseFolder:
                _ = BrowseFolderAsync();
                break;
            case SelectorEntryKind.Target:
                if (entry.Target is not null)
                    AddTargetToPanel(entry.Target);
                break;
        }
    }

    void AddTargetToPanel(PanelTarget target)
    {
        var item = new ShortcutItem
        {
            Kind = target.Kind,
            TargetId = target.Id,
            Name = string.Empty,
        };
        if (!TryStorePanelItem(item, out string? error))
        {
            _selectorError.Value = error;
            return;
        }
        CommitChange();
        CloseSelector();
    }

    void AddPathToPanel(string path)
    {
        if (!ShortcutItemFactory.TryCreateFromPath(path, out ShortcutItem? item) || item is null)
        {
            _selectorError.Value = "无法解析所选路径";
            return;
        }
        if (!TryStorePanelItem(item, out string? error))
        {
            _selectorError.Value = error;
            return;
        }
        CommitChange();
        CloseSelector();
    }

    bool TryStorePanelItem(ShortcutItem item, out string? error)
    {
        error = null;
        if (_config.Panel.TryAddItem(item))
            return true;
        error = $"当前分组已满（最多 {_config.Panel.Capacity} 格）";
        return false;
    }

    async Task BrowseFileAsync()
    {
        try
        {
            StorageProvider files = GetStorageProvider();
            if (!files.IsSupported)
            {
                RunOnUi(() => _selectorError.Value = "当前环境不支持文件选择");
                return;
            }

            var options = new FilePickerOptions
            {
                Title = "选择文件",
                AllowMultiple = false,
            };
            options.FileTypes.Add(CreateFileType("常用程序", ["*.exe", "*.lnk", "*.bat", "*.cmd"]));
            options.FileTypes.Add(CreateFileType("所有文件", ["*"]));
            PickerResult<IReadOnlyList<StorageFile>> picked = await files.PickFilesAsync(options).ConfigureAwait(false);
            RunOnUi(() =>
            {
                if (_editorKind.Peek() != EditorKind.Selector) return;
                if (picked.IsOk && picked.Value is { Count: > 0 } list && !string.IsNullOrWhiteSpace(list[0].Path))
                    AddPathToPanel(list[0].Path);
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() => _selectorError.Value = $"选择文件失败：{ex.Message}");
        }
    }

    async Task BrowseFolderAsync()
    {
        try
        {
            StorageProvider files = GetStorageProvider();
            if (!files.IsSupported)
            {
                RunOnUi(() => _selectorError.Value = "当前环境不支持文件夹选择");
                return;
            }

            PickerResult<StorageFolder> picked = await files.PickFolderAsync(new FilePickerOptions
            {
                Title = "选择文件夹",
                AllowMultiple = false,
            }).ConfigureAwait(false);
            RunOnUi(() =>
            {
                if (_editorKind.Peek() != EditorKind.Selector) return;
                if (picked.IsOk && picked.Value is { Path: { Length: > 0 } path })
                    AddPathToPanel(path);
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() => _selectorError.Value = $"选择文件夹失败：{ex.Message}");
        }
    }

    static StorageProvider GetStorageProvider() =>
        Application.Current?.Platform.Files ?? PlatformServices.Detached.Files;

    static FilePickerFileType CreateFileType(string name, IEnumerable<string> patterns)
    {
        var fileType = new FilePickerFileType(name);
        foreach (string pattern in patterns)
            fileType.Patterns.Add(pattern);
        return fileType;
    }

    void RunOnUi(Action action)
    {
        if (_uiDispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Post(action);
        else
            action();
    }

    static string ResolveDisplayName(ShortcutItem item, PanelTarget? target)
    {
        if (!string.IsNullOrWhiteSpace(item.Name))
            return item.Name.Trim();
        if (target is not null && !string.IsNullOrWhiteSpace(target.Name))
            return target.Name;
        if (!string.IsNullOrWhiteSpace(item.TargetId))
            return item.TargetId!;
        return "不可用";
    }

    void OpenGridEditor()
    {
        _editColumns.Value = _config.Panel.ClampedColumns.ToString();
        _editRows.Value = _config.Panel.ClampedRows.ToString();
        _editError.Value = null;
        _editorKind.Value = EditorKind.Grid;
        _editorToken.Value++;
    }

    static bool TryParseDigit(string key, out int index)
    {
        index = -1;
        if (key.Length != 1 || key[0] < '1' || key[0] > '9') return false;
        index = key[0] - '1';
        return true;
    }
}
