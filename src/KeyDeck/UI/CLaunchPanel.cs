using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;
using KeyDeck.Core.Apps;
using KeyDeck.Core.Configuration;

namespace KeyDeck.UI;

internal sealed class CLaunchPanel : Component
{
    enum EditorKind
    {
        None,
        Tab,
        Grid,
        Cell,
    }

    readonly AppIconCache _icons;
    readonly Action<AppConfig> _requestSave;
    readonly Action<string> _showError;
    readonly Action _onLaunched;
    readonly Action _focusSearch;

    AppConfig _config;

    readonly State<int> _revision = new(0);
    readonly State<int> _activeTab;
    readonly State<EditorKind> _editorKind = new(EditorKind.None);
    readonly State<int> _editTabIndex = new(-1);
    readonly State<int> _editCellIndex = new(-1);
    readonly State<string> _editName = new(string.Empty);
    readonly State<string> _editPath = new(string.Empty);
    readonly State<string> _editColumns = new(string.Empty);
    readonly State<string> _editRows = new(string.Empty);
    readonly State<string?> _editError = new((string?)null);
    readonly State<int> _editorToken = new(0);
    readonly Ref<Element> _editFirstFieldRef = new();

    public CLaunchPanel(
        AppConfig config,
        AppIconCache icons,
        Action<AppConfig> requestSave,
        Action<string> showError,
        Action onLaunched,
        Action focusSearch)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _requestSave = requestSave ?? throw new ArgumentNullException(nameof(requestSave));
        _showError = showError ?? throw new ArgumentNullException(nameof(showError));
        _onLaunched = onLaunched ?? throw new ArgumentNullException(nameof(onLaunched));
        _focusSearch = focusSearch ?? throw new ArgumentNullException(nameof(focusSearch));
        _activeTab = new State<int>(_config.Panel.ActiveIndex);
    }

    public void ApplyConfig(AppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _config = config;
        _editError.Value = null;
        _editorKind.Value = EditorKind.None;
        _editTabIndex.Value = -1;
        _editCellIndex.Value = -1;
        _activeTab.Value = config.Panel.ActiveIndex;
        _revision.Value++;
    }

    public bool HandleKey(KeyEvent e, bool queryEmpty)
    {
        if (_editorKind.Peek() != EditorKind.None)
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
            if (_editorKind.Peek() != EditorKind.None)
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
            ImageSource? icon = _icons.GetByPath(captured.TargetPath);
            if (icon is not null)
            {
                cellChildren.Add(new Image { Source = icon, Width = iconSize, Height = iconSize, Alt = captured.Name });
            }
            else
            {
                cellChildren.Add(new Div
                {
                    Class = "claunch-icon-fallback",
                    Style = $"background-color: {IconFallback.ColorFor(captured.Name)};",
                    Children = [new Text(IconFallback.InitialOf(captured.Name)) { Class = "claunch-initial" }],
                });
            }
            cellChildren.Add(new Text(captured.Name) { Class = "claunch-cell-title" });

            grid.Children.Add(new Div
            {
                Class = "claunch-cell is-filled",
                OnClick = _ => LaunchItem(captured),
                OnPointerDown = e =>
                {
                    if ((e.Button & PointerButtons.Right) != 0)
                        OpenCellEditor(itemIndex);
                },
                Children = cellChildren,
            });
        }

        return new Div
        {
            Class = "claunch-body",
            Children = [grid],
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
        bool isNew = _editCellIndex.Peek() < 0;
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
        };
        if (!isNew)
            actions.Add(PanelButton("删除格子", "is-danger", DeleteCellEditor));
        actions.Add(PanelButton("取消", string.Empty, CancelEditor));

        return BuildEditor(isNew ? "添加格子" : "编辑格子", fields, actions, _editError.Value);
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
        try
        {
            AppLauncher.Launch(item.ToAppEntry());
            _onLaunched();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _showError($"启动失败：{item.Name} — {ex.Message}");
        }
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

        PanelTab? tab = _config.Panel.ActiveTab;
        if (tab is null)
        {
            _editError.Value = "当前没有可用分组";
            return;
        }

        int index = _editCellIndex.Peek();
        if (index >= 0 && index < tab.Items.Count)
        {
            ShortcutItem existing = tab.Items[index];
            if (string.Equals(existing.TargetPath, created.TargetPath, StringComparison.OrdinalIgnoreCase))
            {
                created = new ShortcutItem
                {
                    Name = name.Length > 0 ? name : existing.Name,
                    TargetPath = existing.TargetPath,
                    Arguments = existing.Arguments,
                    WorkingDirectory = existing.WorkingDirectory,
                };
            }
            if (!_config.Panel.ReplaceItem(index, created))
            {
                _editError.Value = "无法更新该格子";
                return;
            }
        }
        else if (!_config.Panel.TryAddItem(created))
        {
            _editError.Value = $"当前分组已满（最多 {_config.Panel.Capacity} 格）";
            return;
        }

        CommitChange();
        CloseEditor();
    }

    void DeleteCellEditor()
    {
        if (!_config.Panel.RemoveItem(_editCellIndex.Peek()))
        {
            _editError.Value = "无法删除该格子";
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
        _editCellIndex.Value = -1;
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
            _editCellIndex.Value = -1;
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

    void OpenCellEditor(int index)
    {
        PanelTab? tab = _config.Panel.ActiveTab;
        if (tab is null) return;
        if (index < 0 || index >= tab.Items.Count)
        {
            OpenNewCellEditor();
            return;
        }
        ShortcutItem item = tab.Items[index];
        _editCellIndex.Value = index;
        _editName.Value = item.Name;
        _editPath.Value = item.TargetPath;
        _editError.Value = null;
        _editorKind.Value = EditorKind.Cell;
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
        _editCellIndex.Value = -1;
        _editName.Value = string.Empty;
        _editPath.Value = string.Empty;
        _editError.Value = null;
        _editorKind.Value = EditorKind.Cell;
        _editorToken.Value++;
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
