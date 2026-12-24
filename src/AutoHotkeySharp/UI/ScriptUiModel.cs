namespace AHK;

public static class ScriptUiControlTypes
{
    public const string Text = "Text";
    public const string Edit = "Edit";
    public const string Button = "Button";
    public const string CheckBox = "CheckBox";
    public const string Radio = "Radio";
    public const string DropDownList = "DropDownList";
    public const string ComboBox = "ComboBox";
    public const string ListBox = "ListBox";
    public const string Progress = "Progress";
    public const string GroupBox = "GroupBox";
    public const string ListView = "ListView";
    public const string TreeView = "TreeView";

    static readonly string[] BuiltinTypes =
    [
        Text,
        Edit,
        Button,
        CheckBox,
        Radio,
        DropDownList,
        ComboBox,
        ListBox,
        Progress,
        GroupBox,
        ListView,
        TreeView,
    ];

    public static IReadOnlyList<string> Builtin => BuiltinTypes;

    public static string Normalize(string? type)
    {
        string trimmed = (type ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            return string.Empty;
        if (trimmed.Equals("DDL", StringComparison.OrdinalIgnoreCase))
            return DropDownList;
        foreach (string builtin in BuiltinTypes)
        {
            if (trimmed.Equals(builtin, StringComparison.OrdinalIgnoreCase))
                return builtin;
        }
        return trimmed;
    }

    public static bool IsBuiltin(string? type)
    {
        string normalized = Normalize(type);
        foreach (string builtin in BuiltinTypes)
        {
            if (normalized.Equals(builtin, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}

public sealed class ScriptUiControlModel
{
    public string Id { get; set; } = string.Empty;

    public string Type { get; set; } = ScriptUiControlTypes.Text;

    /// <summary>Associated variable name declared with the vName option; empty when unnamed.</summary>
    public string Name { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public string Options { get; set; } = string.Empty;

    public int? X { get; set; }

    public int? Y { get; set; }

    public int? Width { get; set; }

    public int? Height { get; set; }

    public bool Visible { get; set; } = true;

    public bool Enabled { get; set; } = true;

    public bool Checked { get; set; }

    public bool ReadOnly { get; set; }

    public bool Password { get; set; }

    public bool MultiLine { get; set; }

    /// <summary>Renders a Text control as selectable read-only text (SelectableTextBlock).</summary>
    public bool Selectable { get; set; }

    public int SelectedIndex { get; set; } = -1;

    public IReadOnlyList<string> Items { get; set; } = [];

    /// <summary>ListView column headers; when empty the host derives default column titles.</summary>
    public IReadOnlyList<string> Columns { get; set; } = [];

    /// <summary>ListView rows (each row holds one cell per column).</summary>
    public IReadOnlyList<ScriptUiListRowModel> Rows { get; set; } = [];

    /// <summary>TreeView root nodes.</summary>
    public IReadOnlyList<ScriptUiTreeNodeModel> Nodes { get; set; } = [];

    /// <summary>Currently selected TreeView node id; 0 means none.</summary>
    public int SelectedNodeId { get; set; }

    public double Min { get; set; }

    public double Max { get; set; } = 100;

    public double Position { get; set; }

    public ScriptUiControlModel Clone()
    {
        return new ScriptUiControlModel
        {
            Id = Id,
            Type = Type,
            Name = Name,
            Text = Text,
            Options = Options,
            X = X,
            Y = Y,
            Width = Width,
            Height = Height,
            Visible = Visible,
            Enabled = Enabled,
            Checked = Checked,
            ReadOnly = ReadOnly,
            Password = Password,
            MultiLine = MultiLine,
            Selectable = Selectable,
            SelectedIndex = SelectedIndex,
            Items = Items is null ? [] : Items.ToArray(),
            Columns = Columns is null ? [] : Columns.ToArray(),
            Rows = Rows is null ? [] : Rows.Select(row => row.Clone()).ToArray(),
            Nodes = Nodes is null ? [] : Nodes.Select(node => node.Clone()).ToArray(),
            SelectedNodeId = SelectedNodeId,
            Min = Min,
            Max = Max,
            Position = Position,
        };
    }
}

public sealed class ScriptUiListRowModel
{
    public IReadOnlyList<string> Cells { get; set; } = [];

    public ScriptUiListRowModel Clone()
    {
        return new ScriptUiListRowModel
        {
            Cells = Cells is null ? [] : Cells.ToArray(),
        };
    }
}

public sealed class ScriptUiTreeNodeModel
{
    public long Id { get; set; }

    public string Text { get; set; } = string.Empty;

    public bool Expanded { get; set; }

    public bool IsEnabled { get; set; } = true;

    public IReadOnlyList<ScriptUiTreeNodeModel> Children { get; set; } = [];

    public ScriptUiTreeNodeModel Clone()
    {
        return new ScriptUiTreeNodeModel
        {
            Id = Id,
            Text = Text,
            Expanded = Expanded,
            IsEnabled = IsEnabled,
            Children = Children is null ? [] : Children.Select(child => child.Clone()).ToArray(),
        };
    }
}

public sealed class ScriptUiWindowModel
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public double Width { get; set; } = 480;

    public double Height { get; set; } = 320;

    public int? X { get; set; }

    public int? Y { get; set; }

    public bool Resizable { get; set; }

    public bool AlwaysOnTop { get; set; }

    public bool Visible { get; set; }

    public IReadOnlyList<ScriptUiControlModel> Controls { get; set; } = [];

    /// <summary>Optional menu bar attached through Gui.MenuBar.</summary>
    public ScriptUiMenuModel? MenuBar { get; set; }

    public ScriptUiWindowModel Clone()
    {
        return new ScriptUiWindowModel
        {
            Id = Id,
            Title = Title,
            Width = Width,
            Height = Height,
            X = X,
            Y = Y,
            Resizable = Resizable,
            AlwaysOnTop = AlwaysOnTop,
            Visible = Visible,
            Controls = Controls is null ? [] : Controls.Select(control => control.Clone()).ToArray(),
            MenuBar = MenuBar?.Clone(),
        };
    }
}

public sealed class ScriptUiMenuItemModel
{
    public string Id { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public bool IsSeparator { get; set; }

    public bool IsEnabled { get; set; } = true;

    public bool IsChecked { get; set; }

    public ScriptUiMenuModel? Submenu { get; set; }

    public ScriptUiMenuItemModel Clone()
    {
        return new ScriptUiMenuItemModel
        {
            Id = Id,
            Text = Text,
            IsSeparator = IsSeparator,
            IsEnabled = IsEnabled,
            IsChecked = IsChecked,
            Submenu = Submenu?.Clone(),
        };
    }
}

public sealed class ScriptUiMenuModel
{
    public string Id { get; set; } = string.Empty;

    public IReadOnlyList<ScriptUiMenuItemModel> Items { get; set; } = [];

    public ScriptUiMenuModel Clone()
    {
        return new ScriptUiMenuModel
        {
            Id = Id,
            Items = Items is null ? [] : Items.Select(item => item.Clone()).ToArray(),
        };
    }
}

/// <summary>Event raised by the host UI (or a menu) back to the running script.</summary>
public sealed class ScriptUiEvent
{
    /// <summary>Window id for window/control events, menu id for menu item events.</summary>
    public string WindowId { get; init; } = string.Empty;

    /// <summary>Control id for control events, menu item id for menu item events; null/empty for window events.</summary>
    public string? ControlId { get; init; }

    /// <summary>Click, Change, DoubleClick, Focus, LoseFocus, Close, Escape, Size.</summary>
    public string EventName { get; init; } = string.Empty;

    /// <summary>New value for Change events, or menu item text for menu events.</summary>
    public string? Value { get; init; }

    /// <summary>Selected index for list control Change events (ListView: row index).</summary>
    public int? Index { get; init; }

    /// <summary>Column index for ListView ColClick events.</summary>
    public int? Column { get; init; }
}

/// <summary>
/// Window, control update and event plumbing implemented by the host UI framework.
/// Calls are issued from the script thread; implementations marshal to their UI thread.
/// </summary>
public interface IScriptGuiHost
{
    void ShowWindow(ScriptUiWindowModel window, Action<ScriptUiEvent> postEvent);

    void UpdateWindow(ScriptUiWindowModel window);

    void HideWindow(string windowId);

    void CloseWindow(string windowId);

    void ShowMenu(ScriptUiMenuModel menu, int x, int y, Action<ScriptUiEvent> postEvent);

    void CloseMenu(string menuId);
}

public sealed class ScriptUiControlFactoryContext
{
    public ScriptUiControlFactoryContext(ScriptUiControlModel model, Action<ScriptUiEvent> postEvent)
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
        PostEvent = postEvent ?? throw new ArgumentNullException(nameof(postEvent));
    }

    public ScriptUiControlModel Model { get; }

    public Action<ScriptUiEvent> PostEvent { get; }
}

public delegate object? ScriptUiControlFactory(ScriptUiControlFactoryContext context);

/// <summary>
/// Host-side registry that lets custom controls (for example Markdown or an AI chat panel)
/// be rendered without changing ahk.dll.
/// </summary>
public sealed class ScriptUiControlFactoryRegistry
{
    readonly Dictionary<string, ScriptUiControlFactory> _factories = new(StringComparer.OrdinalIgnoreCase);

    public void Register(string controlType, ScriptUiControlFactory factory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(controlType);
        ArgumentNullException.ThrowIfNull(factory);
        _factories[controlType.Trim()] = factory;
    }

    public bool Unregister(string controlType)
    {
        if (string.IsNullOrWhiteSpace(controlType))
            return false;
        return _factories.Remove(controlType.Trim());
    }

    public bool IsRegistered(string? controlType) =>
        !string.IsNullOrWhiteSpace(controlType) && _factories.ContainsKey(controlType.Trim());

    public IReadOnlyCollection<string> RegisteredTypes => _factories.Keys;

    public bool TryCreate(string? controlType, ScriptUiControlFactoryContext context, out object? control)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!string.IsNullOrWhiteSpace(controlType) &&
            _factories.TryGetValue(controlType.Trim(), out ScriptUiControlFactory? factory))
        {
            control = factory(context);
            return true;
        }

        control = null;
        return false;
    }
}
