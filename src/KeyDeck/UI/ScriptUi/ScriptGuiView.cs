using AHK;
using AwAUI.Controls;
using AwAUI.UI;
using System.Globalization;

namespace KeyDeck.UI.ScriptUi;

/// <summary>
/// Renders one <see cref="ScriptUiWindowModel"/> snapshot with AwAUI components. The view is
/// rebuilt from the latest snapshot whenever the script updates the window or a control.
/// </summary>
internal sealed class ScriptGuiView : Component
{
    readonly State<int> _revision = new(0);
    readonly Action<ScriptUiEvent> _postEvent;
    readonly ScriptUiControlFactoryRegistry _factories;
    readonly Ref<Element> _rootRef = new();
    ScriptUiWindowModel _model;

    public ScriptGuiView(ScriptUiWindowModel model, Action<ScriptUiEvent> postEvent, ScriptUiControlFactoryRegistry factories)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        _postEvent = postEvent ?? throw new ArgumentNullException(nameof(postEvent));
        _factories = factories ?? throw new ArgumentNullException(nameof(factories));
    }

    public void UpdateModel(ScriptUiWindowModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        _revision.Value++;
    }

    public void FocusRoot() => _rootRef.Current?.Focus(new FocusOptions());

    protected override string? GlobalStyleSheet => ScriptUiStyles.Css;

    protected override Node Build()
    {
        _ = _revision.Value;
        ScriptUiWindowModel model = _model;
        IReadOnlyList<ScriptUiControlModel> controls = model.Controls;
        Dictionary<string, int> radioGroups = AssignRadioGroups(controls);
        var stack = new Div { Class = "script-gui-stack" };

        int index = 0;
        while (index < controls.Count)
        {
            ScriptUiControlModel control = controls[index];
            if (IsType(control, ScriptUiControlTypes.GroupBox))
            {
                int end = index + 1;
                while (end < controls.Count && !IsType(controls[end], ScriptUiControlTypes.GroupBox))
                    end++;
                stack.Children.Add(BuildGroupBox(model.Id, control, controls, index + 1, end, radioGroups));
                index = end;
            }
            else
            {
                stack.Children.Add(BuildControl(model.Id, control, radioGroups));
                index++;
            }
        }

        var root = new Div
        {
            Ref = _rootRef,
            Class = "script-gui-root",
            TabIndex = 0,
            OnKeyDown = e => HandleKey(e, model.Id),
        };
        if (model.MenuBar is { } menuBar && menuBar.Items.Count > 0)
            root.Children.Add(BuildMenuBar(model.Id, menuBar));
        root.Children.Add(new ScrollViewer
        {
            Class = "script-gui-scroll",
            VerticalScroll = true,
            HorizontalScroll = false,
            Content = stack,
        });
        return root;
    }

    Node BuildMenuBar(string windowId, ScriptUiMenuModel menuBar)
    {
        var children = new NodeList();
        foreach (ScriptUiMenuItemModel item in menuBar.Items)
            children.Add(BuildMenuItem(windowId, item));
        return new AwAUI.Controls.Menu { Class = "script-gui-menubar", Children = children };
    }

    Node BuildMenuItem(string windowId, ScriptUiMenuItemModel item)
    {
        if (item.IsSeparator)
            return new MenuItem { Header = "—", IsEnabled = false };

        var menuItem = new MenuItem
        {
            Header = item.Text.Replace("&", string.Empty, StringComparison.Ordinal),
            IsEnabled = item.IsEnabled,
        };
        if (item.IsChecked)
            menuItem.IsChecked = true;

        ScriptUiMenuModel? submenu = item.Submenu;
        if (submenu is not null)
        {
            var subItems = new NodeList();
            foreach (ScriptUiMenuItemModel child in submenu.Items)
                subItems.Add(BuildMenuItem(windowId, child));
            menuItem.Children = subItems;
        }
        else
        {
            ScriptUiMenuItemModel captured = item;
            menuItem.OnClick = _ => Emit(windowId, captured.Id, "Click", captured.Text, null);
        }
        return menuItem;
    }

    Node BuildGroupBox(
        string windowId,
        ScriptUiControlModel group,
        IReadOnlyList<ScriptUiControlModel> controls,
        int start,
        int end,
        Dictionary<string, int> radioGroups)
    {
        var body = new Div { Class = "script-gui-group-body" };
        for (int i = start; i < end; i++)
            body.Children.Add(BuildControl(windowId, controls[i], radioGroups));

        var inner = new Div
        {
            Class = "script-gui-group-inner",
            Children =
            [
                new Text(group.Text) { Class = "script-gui-group-title" },
                body,
            ],
        };

        var border = new Border { Class = "script-gui-group", Content = inner };
        ApplyStyle(border, group);
        return border;
    }

    Node BuildControl(string windowId, ScriptUiControlModel control, Dictionary<string, int> radioGroups)
    {
        Node core = BuildControlCore(windowId, control, radioGroups);
        ApplyStyle(core, control);

        return new Div
        {
            Class = "script-gui-field",
            OnKeyDown = e => HandleKey(e, windowId),
            OnFocusIn = _ => Emit(windowId, control.Id, "Focus", null, null),
            OnFocusOut = _ => Emit(windowId, control.Id, "LoseFocus", null, null),
            Children = [core],
        };
    }

    Node BuildControlCore(string windowId, ScriptUiControlModel control, Dictionary<string, int> radioGroups)
    {
        string type = ScriptUiControlTypes.Normalize(control.Type);
        if (type.Equals(ScriptUiControlTypes.Edit, StringComparison.Ordinal))
        {
            return new TextBox
            {
                Class = control.MultiLine ? "script-gui-edit is-multiline" : "script-gui-edit",
                DefaultText = control.Text,
                AcceptsReturn = control.MultiLine,
                IsReadOnly = control.ReadOnly,
                IsPassword = control.Password,
                IsEnabled = control.Enabled,
                TextChanged = value => Emit(windowId, control.Id, "Change", value ?? string.Empty, null),
            };
        }

        if (type.Equals(ScriptUiControlTypes.Button, StringComparison.Ordinal))
        {
            return new AwAUI.Controls.Button
            {
                Class = "script-gui-button",
                IsEnabled = control.Enabled,
                OnClick = _ => Emit(windowId, control.Id, "Click", null, null),
                Children = [new Text(control.Text)],
            };
        }

        if (type.Equals(ScriptUiControlTypes.CheckBox, StringComparison.Ordinal))
        {
            return new CheckBox
            {
                Class = "script-gui-check",
                DefaultIsChecked = control.Checked,
                IsEnabled = control.Enabled,
                IsCheckedChanged = value => Emit(windowId, control.Id, "Change", value == true ? "1" : "0", null),
                Children = [new Text(control.Text)],
            };
        }

        if (type.Equals(ScriptUiControlTypes.Radio, StringComparison.Ordinal))
        {
            radioGroups.TryGetValue(control.Id, out int group);
            return new RadioButton
            {
                Class = "script-gui-radio",
                GroupName = windowId + "-radio-" + group,
                DefaultIsChecked = control.Checked,
                IsEnabled = control.Enabled,
                IsCheckedChanged = value => Emit(windowId, control.Id, "Change", value ? "1" : "0", null),
                Children = [new Text(control.Text)],
            };
        }

        if (type.Equals(ScriptUiControlTypes.DropDownList, StringComparison.Ordinal) ||
            type.Equals(ScriptUiControlTypes.ComboBox, StringComparison.Ordinal))
        {
            return new ComboBox
            {
                Class = "script-gui-combo",
                IsEnabled = control.Enabled,
                ItemsSource = control.Items.ToList(),
                ItemTemplate = item => new Text(item?.ToString() ?? string.Empty),
                DefaultSelectedIndex = control.SelectedIndex,
                SelectedIndexChanged = index => EmitListChange(windowId, control, index),
            };
        }

        if (type.Equals(ScriptUiControlTypes.ListBox, StringComparison.Ordinal))
        {
            return new ListBox
            {
                Class = "script-gui-list",
                IsEnabled = control.Enabled,
                ItemsSource = control.Items.ToList(),
                ItemTemplate = item => new Text(item?.ToString() ?? string.Empty),
                DefaultSelectedIndex = control.SelectedIndex,
                SelectedIndexChanged = index => EmitListChange(windowId, control, index),
            };
        }

        if (type.Equals(ScriptUiControlTypes.Progress, StringComparison.Ordinal))
        {
            return new ProgressBar
            {
                Class = "script-gui-progress",
                Minimum = control.Min,
                Maximum = control.Max,
                DefaultValue = control.Position,
            };
        }

        if (type.Equals(ScriptUiControlTypes.ListView, StringComparison.Ordinal))
            return BuildListView(windowId, control);

        if (type.Equals(ScriptUiControlTypes.TreeView, StringComparison.Ordinal))
            return BuildTreeView(windowId, control);

        if (type.Equals(ScriptUiControlTypes.Text, StringComparison.Ordinal))
        {
            if (control.Selectable)
                return new AwAUI.UI.SelectableTextBlock(control.Text) { Class = "script-gui-text is-selectable" };
            return new Text(control.Text) { Class = "script-gui-text" };
        }

        return BuildCustomControl(windowId, control);
    }

    Node BuildListView(string windowId, ScriptUiControlModel control)
    {
        IReadOnlyList<string> columns = ResolveListColumns(control);
        int columnCount = columns.Count;
        var rows = new List<ListViewRowItem>(control.Rows.Count);
        for (int i = 0; i < control.Rows.Count; i++)
            rows.Add(new ListViewRowItem(i, control.Rows[i].Cells));

        var root = new Div { Class = "script-gui-listview" };
        if (columnCount > 0)
        {
            var header = new Div { Class = "script-listview-header" };
            for (int c = 0; c < columnCount; c++)
            {
                int column = c;
                header.Children.Add(new Div
                {
                    Class = "script-listview-header-cell",
                    OnClick = _ => Emit(
                        windowId,
                        control.Id,
                        "ColClick",
                        (column + 1).ToString(CultureInfo.InvariantCulture),
                        null,
                        column),
                    Children = [new Text(columns[column]) { Class = "script-listview-header-text" }],
                });
            }
            root.Children.Add(header);
        }

        var listBox = new ListBox
        {
            Class = "script-gui-listview-list",
            IsEnabled = control.Enabled,
            ItemsSource = rows,
            ItemTemplate = item =>
            {
                var rowItem = item as ListViewRowItem;
                int rowIndex = rowItem?.Index ?? 0;
                IReadOnlyList<string> cells = rowItem?.Cells ?? [];
                var row = new Div { Class = "script-listview-row" };
                int count = Math.Max(columnCount, cells.Count);
                for (int c = 0; c < count; c++)
                {
                    int column = c;
                    string cell = c < cells.Count ? cells[c] : string.Empty;
                    row.Children.Add(new Div
                    {
                        Class = "script-listview-cell",
                        OnClick = _ => Emit(
                            windowId,
                            control.Id,
                            "ColClick",
                            (column + 1).ToString(CultureInfo.InvariantCulture),
                            rowIndex,
                            column),
                        OnDoubleClick = _ => Emit(
                            windowId,
                            control.Id,
                            "ItemActivate",
                            (rowIndex + 1).ToString(CultureInfo.InvariantCulture),
                            rowIndex),
                        Children = [new Text(cell) { Class = "script-listview-cell-text" }],
                    });
                }
                return row;
            },
            DefaultSelectedIndex = control.SelectedIndex,
            SelectedIndexChanged = index => Emit(
                windowId,
                control.Id,
                "ItemSelect",
                (index + 1).ToString(CultureInfo.InvariantCulture),
                index),
        };
        root.Children.Add(listBox);
        return root;
    }

    Node BuildTreeView(string windowId, ScriptUiControlModel control)
    {
        var items = new List<TreeViewItem>();
        var expanded = new List<object>();
        CollectTreeItems(control.Nodes, items, expanded);
        var previousExpanded = new HashSet<long>();
        foreach (object key in expanded)
            previousExpanded.Add(KeyToNodeId(key));

        var tree = new TreeView
        {
            Class = "script-gui-treeview",
            IsEnabled = control.Enabled,
            Items = items,
            ItemTemplate = item => new Text(item.Header ?? string.Empty) { Class = "script-tree-item" },
            DefaultExpandedKeys = expanded,
            SelectedKeyChanged = key =>
            {
                long id = KeyToNodeId(key);
                Emit(windowId, control.Id, "ItemSelect", id.ToString(CultureInfo.InvariantCulture), (int)id);
            },
            ExpandedKeysChanged = keys =>
            {
                var now = new HashSet<long>();
                if (keys is not null)
                {
                    foreach (object key in keys)
                        now.Add(KeyToNodeId(key));
                }
                foreach (long id in now)
                {
                    if (!previousExpanded.Contains(id))
                        Emit(windowId, control.Id, "ItemExpand", id.ToString(CultureInfo.InvariantCulture), (int)id);
                }
                foreach (long id in previousExpanded)
                {
                    if (!now.Contains(id))
                        Emit(windowId, control.Id, "ItemCollapse", id.ToString(CultureInfo.InvariantCulture), (int)id);
                }
                previousExpanded = now;
            },
            ItemActivated = item =>
            {
                long id = KeyToNodeId(item.Key);
                Emit(windowId, control.Id, "DoubleClick", id.ToString(CultureInfo.InvariantCulture), (int)id);
            },
        };
        if (control.SelectedNodeId > 0)
            tree.DefaultSelectedKey = (long)control.SelectedNodeId;
        return tree;
    }

    static IReadOnlyList<string> ResolveListColumns(ScriptUiControlModel control)
    {
        if (control.Columns.Count > 0)
        {
            var result = new string[control.Columns.Count];
            for (int i = 0; i < result.Length; i++)
                result[i] = string.IsNullOrEmpty(control.Columns[i]) ? "列" + (i + 1).ToString(CultureInfo.InvariantCulture) : control.Columns[i];
            return result;
        }

        int max = 0;
        foreach (ScriptUiListRowModel row in control.Rows)
            max = Math.Max(max, row.Cells.Count);
        if (max == 0)
            return [];
        var derived = new string[max];
        for (int i = 0; i < max; i++)
            derived[i] = "列" + (i + 1).ToString(CultureInfo.InvariantCulture);
        return derived;
    }

    static void CollectTreeItems(IReadOnlyList<ScriptUiTreeNodeModel> nodes, List<TreeViewItem> target, List<object> expanded)
    {
        foreach (ScriptUiTreeNodeModel node in nodes)
        {
            var children = new List<TreeViewItem>();
            CollectTreeItems(node.Children, children, expanded);
            if (node.Expanded)
                expanded.Add(node.Id);
            target.Add(new TreeViewItem(
                node.Id,
                node.Text,
                children.Count > 0 ? children : null,
                node.IsEnabled,
                node.Children.Count > 0));
        }
    }

    static long KeyToNodeId(object? key)
    {
        if (key is null)
            return 0;
        try
        {
            return Convert.ToInt64(key, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            return 0;
        }
    }

    Node BuildCustomControl(string windowId, ScriptUiControlModel control)
    {
        var context = new ScriptUiControlFactoryContext(control, _postEvent);
        if (_factories.TryCreate(control.Type, context, out object? created) && created is Node node)
            return node;
        return new Text($"[未注册控件: {control.Type}]") { Class = "script-gui-text" };
    }

    void EmitListChange(string windowId, ScriptUiControlModel control, int index)
    {
        string value = index >= 0 && index < control.Items.Count ? control.Items[index] : string.Empty;
        Emit(windowId, control.Id, "Change", value, index);
    }

    void Emit(string windowId, string? controlId, string eventName, string? value, int? index, int? column = null)
    {
        _postEvent(new ScriptUiEvent
        {
            WindowId = windowId,
            ControlId = controlId,
            EventName = eventName,
            Value = value,
            Index = index,
            Column = column,
        });
    }

    void HandleKey(KeyEvent e, string windowId)
    {
        if (e.Key != "Escape")
            return;
        e.PreventDefault();
        e.StopPropagation();
        Emit(windowId, null, "Escape", null, null);
    }

    static Dictionary<string, int> AssignRadioGroups(IReadOnlyList<ScriptUiControlModel> controls)
    {
        var groups = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int group = -1;
        bool previousWasRadio = false;
        foreach (ScriptUiControlModel control in controls)
        {
            bool isRadio = IsType(control, ScriptUiControlTypes.Radio);
            if (isRadio)
            {
                if (!previousWasRadio)
                    group++;
                groups[control.Id] = group;
            }
            previousWasRadio = isRadio;
        }
        return groups;
    }

    static void ApplyStyle(Node node, ScriptUiControlModel control)
    {
        string style = BuildStyle(control);
        if (style.Length == 0)
            return;
        if (node is ElementNode element)
            element.Style = style;
        else if (node is AwAUI.Controls.Control nativeControl)
            nativeControl.Style = style;
    }

    static string BuildStyle(ScriptUiControlModel control)
    {
        var parts = new List<string>();
        if (control.Width is int width && width > 0)
            parts.Add($"width: {width}px");
        if (control.Height is int height && height > 0)
            parts.Add($"height: {height}px");
        if (!control.Visible)
            parts.Add("display: none");
        return string.Join("; ", parts);
    }

    static bool IsType(ScriptUiControlModel control, string type) =>
        control.Type.Equals(type, StringComparison.OrdinalIgnoreCase);
}

internal sealed class ListViewRowItem
{
    public ListViewRowItem(int index, IReadOnlyList<string> cells)
    {
        Index = index;
        Cells = cells;
    }

    public int Index { get; }

    public IReadOnlyList<string> Cells { get; }

    public override string ToString() => Cells.Count > 0 ? Cells[0] : string.Empty;
}

internal sealed class ScriptMenuView : Component
{
    readonly State<int> _revision = new(0);
    readonly State<string?> _expandedItem = new(default(string?));
    readonly ScriptUiMenuModel _menu;
    readonly Action<ScriptUiMenuItemModel> _onSelect;
    readonly Action<double>? _resizeHeight;

    public ScriptMenuView(ScriptUiMenuModel menu, Action<ScriptUiMenuItemModel> onSelect, Action<double>? resizeHeight = null)
    {
        _menu = menu ?? throw new ArgumentNullException(nameof(menu));
        _onSelect = onSelect ?? throw new ArgumentNullException(nameof(onSelect));
        _resizeHeight = resizeHeight;
    }

    protected override string? GlobalStyleSheet => ScriptUiStyles.Css;

    internal static double ComputeHeight(IReadOnlyList<ScriptUiMenuItemModel> items, string? expandedItemId)
    {
        double height = 12;
        foreach (ScriptUiMenuItemModel item in items)
        {
            if (item.IsSeparator)
            {
                height += 9;
                continue;
            }
            height += 32;
            if (item.Submenu is not null &&
                expandedItemId is not null &&
                expandedItemId.Equals(item.Id, StringComparison.OrdinalIgnoreCase))
            {
                height += ComputeHeight(item.Submenu.Items, expandedItemId);
            }
        }
        return height;
    }

    protected override Node Build()
    {
        _ = _revision.Value;
        string? expanded = _expandedItem.Value;
        var list = new Div { Class = "script-menu" };
        AppendItems(list, _menu.Items, expanded, 0);
        return list;
    }

    void AppendItems(Div container, IReadOnlyList<ScriptUiMenuItemModel> items, string? expanded, int depth)
    {
        foreach (ScriptUiMenuItemModel item in items)
        {
            if (item.IsSeparator)
            {
                container.Children.Add(new Div { Class = "script-menu-separator" });
                continue;
            }

            ScriptUiMenuItemModel captured = item;
            bool hasSubmenu = item.Submenu is not null;
            bool isExpanded = hasSubmenu && expanded is not null &&
                              expanded.Equals(item.Id, StringComparison.OrdinalIgnoreCase);
            string label = item.Text.Replace("&", string.Empty, StringComparison.Ordinal);
            string prefix = item.IsChecked ? "✓ " : string.Empty;
            string suffix = hasSubmenu ? (isExpanded ? "  ▾" : "  ▸") : string.Empty;

            string classes = depth > 0 ? "script-menu-item is-sub" : "script-menu-item";
            if (!item.IsEnabled)
                classes += " is-disabled";
            var row = new Div { Class = classes };
            if (item.IsEnabled)
            {
                row.OnClick = _ =>
                {
                    if (captured.Submenu is not null)
                    {
                        _expandedItem.Value = isExpanded ? null : captured.Id;
                        _revision.Value++;
                        _resizeHeight?.Invoke(ComputeHeight(_menu.Items, _expandedItem.Value));
                    }
                    else
                    {
                        _onSelect(captured);
                    }
                };
            }
            row.Children.Add(new Text(prefix + label + suffix) { Class = "script-menu-item-text" });
            container.Children.Add(row);

            if (hasSubmenu && isExpanded && item.Submenu is not null)
            {
                var sub = new Div { Class = "script-menu-submenu" };
                AppendItems(sub, item.Submenu.Items, expanded, depth + 1);
                container.Children.Add(sub);
            }
        }
    }
}
