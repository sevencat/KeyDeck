using System.Collections.Concurrent;
using System.Globalization;
using AHK.Values;

namespace AHK.Runtime;

internal sealed class ScriptGuiWindowState
{
    public ScriptGuiWindowState(string id, ScriptUiWindowModel model)
    {
        Id = id;
        Model = model;
    }

    public string Id { get; }

    public ScriptUiWindowModel Model { get; }

    public ScriptGuiWindowObject Object { get; set; } = null!;

    public List<ScriptGuiControlState> Controls { get; } = [];

    public Dictionary<string, ScriptGuiControlState> ControlsById { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, ScriptGuiControlState> ControlsByName { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, AhkFunction> Handlers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, AhkFunction> CommandHandlers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public ScriptGuiMenuState? MenuBarState { get; set; }

    public Dictionary<string, int> TypeCounters { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsShown { get; set; }

    public bool HostOpen { get; set; }

    public bool Destroyed { get; set; }
}

internal sealed class ScriptGuiControlState
{
    public ScriptGuiControlState(ScriptGuiWindowState window, ScriptUiControlModel model)
    {
        Window = window;
        Model = model;
    }

    public ScriptGuiWindowState Window { get; }

    public ScriptUiControlModel Model { get; }

    public ScriptGuiControlObject Object { get; set; } = null!;

    public Dictionary<string, AhkFunction> Handlers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int NextTreeNodeId { get; set; } = 1;
}

internal sealed class ScriptGuiMenuState
{
    public ScriptGuiMenuState(string id, bool isMenuBar)
    {
        Id = id;
        IsMenuBar = isMenuBar;
    }

    public string Id { get; }

    public bool IsMenuBar { get; }

    public ScriptGuiMenuObject Object { get; set; } = null!;

    public List<ScriptUiMenuItemModel> Items { get; } = [];

    public Dictionary<string, AhkFunction> Handlers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, ScriptGuiMenuState> Submenus { get; } = new(StringComparer.OrdinalIgnoreCase);

    public ScriptGuiMenuState? Parent { get; set; }

    public ScriptGuiWindowState? AttachedWindow { get; set; }

    public bool Shown { get; set; }
}

/// <summary>
/// Script-side Gui/GuiControl/Menu state for one interpreter run. UI operations are forwarded to
/// <see cref="IScriptGuiHost"/>; UI events are queued and dispatched later on the script thread
/// (during Sleep checkpoints or the event loop that runs after the top-level script ends).
/// </summary>
internal sealed class ScriptGuiManager
{
    const double DefaultWindowWidth = 480;
    const double DefaultWindowHeight = 320;

    static readonly string[] WindowEventNames = ["Close", "Escape", "Size"];
    static readonly string[] ControlEventNames =
    [
        "Click",
        "Change",
        "DoubleClick",
        "Focus",
        "LoseFocus",
        "ItemSelect",
        "ItemActivate",
        "ColClick",
        "ItemExpand",
        "ItemCollapse",
    ];

    readonly Interpreter _interpreter;
    readonly IScriptGuiHost? _host;
    readonly object _sync = new();
    readonly Dictionary<string, ScriptGuiWindowState> _windows = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, ScriptGuiMenuState> _menus = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentQueue<ScriptUiEvent> _queue = new();
    readonly SemaphoreSlim _signal = new(0);
    int _nextWindowId = 1;
    int _nextMenuId = 1;
    int _nextMenuItemId = 1;

    public ScriptGuiManager(Interpreter interpreter, IScriptGuiHost? host)
    {
        _interpreter = interpreter ?? throw new ArgumentNullException(nameof(interpreter));
        _host = host;
    }

    public bool HasGuestWindows
    {
        get
        {
            lock (_sync)
            {
                foreach (ScriptGuiWindowState state in _windows.Values)
                {
                    if (state.IsShown && !state.Destroyed)
                        return true;
                }
                foreach (ScriptGuiMenuState menu in _menus.Values)
                {
                    if (menu.Shown)
                        return true;
                }
                return false;
            }
        }
    }

    public ScriptGuiWindowObject CreateWindow(string? options, string? title)
    {
        lock (_sync)
        {
            string id = "gui" + _nextWindowId.ToString(CultureInfo.InvariantCulture);
            _nextWindowId++;
            var model = new ScriptUiWindowModel
            {
                Id = id,
                Title = string.IsNullOrWhiteSpace(title) ? DefaultTitle() : title!,
                Width = DefaultWindowWidth,
                Height = DefaultWindowHeight,
            };
            ApplyWindowOptions(model, options);
            var state = new ScriptGuiWindowState(id, model);
            var window = new ScriptGuiWindowObject(this, state);
            state.Object = window;
            _windows[id] = state;
            return window;
        }
    }

    public ScriptGuiMenuObject CreateMenu(bool isMenuBar = false)
    {
        lock (_sync)
        {
            string id = (isMenuBar ? "menubar" : "menu") + _nextMenuId.ToString(CultureInfo.InvariantCulture);
            _nextMenuId++;
            var state = new ScriptGuiMenuState(id, isMenuBar);
            var menu = new ScriptGuiMenuObject(this, state);
            state.Object = menu;
            _menus[id] = state;
            return menu;
        }
    }

    string DefaultTitle()
    {
        string name = _interpreter.Options.ScriptName;
        if (string.IsNullOrWhiteSpace(name) ||
            name.Equals("script", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("adhoc", StringComparison.OrdinalIgnoreCase))
        {
            return "KeyDeck";
        }
        return name;
    }

    // ----- Window commands -----

    public void ShowWindow(ScriptGuiWindowState state, string? options)
    {
        IScriptGuiHost host = _host ?? throw new AhkException("Script GUI host is not available.");
        ScriptUiWindowModel snapshot;
        lock (_sync)
        {
            ApplyShowOptions(state.Model, options);
            state.Model.Visible = true;
            state.IsShown = true;
            state.Destroyed = false;
            snapshot = SnapshotLocked(state);
        }

        try
        {
            host.ShowWindow(snapshot, PostEvent);
        }
        catch
        {
            lock (_sync)
            {
                state.IsShown = false;
                state.Model.Visible = false;
            }
            throw;
        }

        lock (_sync)
        {
            state.HostOpen = true;
        }
    }

    public void HideWindow(ScriptGuiWindowState state)
    {
        bool hostOpen;
        lock (_sync)
        {
            state.Model.Visible = false;
            state.IsShown = false;
            hostOpen = state.HostOpen;
        }

        if (hostOpen)
            _host?.HideWindow(state.Id);
    }

    public void DestroyWindow(ScriptGuiWindowState state)
    {
        bool hostOpen;
        lock (_sync)
        {
            state.Model.Visible = false;
            state.IsShown = false;
            state.Destroyed = true;
            hostOpen = state.HostOpen;
            state.HostOpen = false;
        }

        if (hostOpen)
            _host?.CloseWindow(state.Id);
    }

    public string GetWindowTitle(ScriptGuiWindowState state)
    {
        lock (_sync)
        {
            return state.Model.Title;
        }
    }

    public void SetWindowTitle(ScriptGuiWindowState state, string title)
    {
        lock (_sync)
        {
            state.Model.Title = title;
        }
        NotifyWindowChanged(state);
    }

    public void SetWindowOption(ScriptGuiWindowState state, string options)
    {
        lock (_sync)
        {
            ApplyShowOptions(state.Model, options);
        }
        NotifyWindowChanged(state);
    }

    public ScriptGuiMenuObject? GetWindowMenuBar(ScriptGuiWindowState state)
    {
        lock (_sync)
        {
            return state.MenuBarState?.Object;
        }
    }

    public void SetWindowMenuBar(ScriptGuiWindowState state, object? value)
    {
        ScriptGuiMenuState? previous;
        lock (_sync)
        {
            previous = state.MenuBarState;
            if (value is null || (value is string text && text.Length == 0))
            {
                state.MenuBarState = null;
            }
            else if (value is ScriptGuiMenuObject menuObject && menuObject.State.IsMenuBar)
            {
                state.MenuBarState = menuObject.State;
                menuObject.State.AttachedWindow = state;
            }
            else
            {
                throw new AhkException("Gui.MenuBar must be assigned a MenuBar object.");
            }

            if (previous is not null && !ReferenceEquals(previous, state.MenuBarState) && ReferenceEquals(previous.AttachedWindow, state))
                previous.AttachedWindow = null;
        }
        NotifyWindowChanged(state);
    }

    public void RegisterWindowCommand(ScriptGuiWindowState state, string eventNameOrCode, object? callback, object? addRemove)
    {
        string[] normalizedNames = MapNotifyEventNames(eventNameOrCode);
        AhkFunction? handler = ResolveHandler(callback, addRemove);
        lock (_sync)
        {
            foreach (string normalized in normalizedNames)
            {
                if (handler is null)
                    state.CommandHandlers.Remove(normalized);
                else
                    state.CommandHandlers[normalized] = handler;
            }
        }
    }

    public ScriptGuiControlState ResolveControlState(ScriptGuiWindowState window, object? controlSpec)
    {
        if (controlSpec is ScriptGuiControlObject controlObject)
        {
            if (!ReferenceEquals(controlObject.State.Window, window))
                throw new AhkException("The control does not belong to this window.");
            return controlObject.State;
        }

        string name = AhkValueOps.ToStringValue(controlSpec);
        lock (_sync)
        {
            if (window.ControlsById.TryGetValue(name, out ScriptGuiControlState? byId) ||
                window.ControlsByName.TryGetValue(name, out byId))
            {
                return byId;
            }
        }
        throw new AhkException($"Control '{name}' was not found in the window.");
    }

    // ----- Control creation and lookup -----

    public ScriptGuiControlObject AddControl(ScriptGuiWindowState window, string typeText, string? options, object? text)
    {
        string type = ScriptUiControlTypes.Normalize(typeText);
        if (type.Length == 0)
            throw new AhkException("Control type is required.");

        ScriptGuiControlObject control;
        lock (_sync)
        {
            window.TypeCounters.TryGetValue(type, out int count);
            string id;
            do
            {
                count++;
                id = type + count.ToString(CultureInfo.InvariantCulture);
            }
            while (window.ControlsById.ContainsKey(id));
            window.TypeCounters[type] = count;

            var model = new ScriptUiControlModel
            {
                Id = id,
                Type = type,
                Options = options ?? string.Empty,
            };
            if (text is AhkArray array)
            {
                var items = new string[array.Length];
                for (int i = 1; i <= array.Length; i++)
                    items[i - 1] = AhkValueOps.ToStringValue(array.Get(i));
                model.Items = items;
            }
            else if (text is not null)
            {
                model.Text = AhkValueOps.ToStringValue(text);
            }
            ApplyControlOptions(model, options);

            var controlState = new ScriptGuiControlState(window, model);
            control = new ScriptGuiControlObject(this, controlState);
            controlState.Object = control;
            window.Controls.Add(controlState);
            window.ControlsById[id] = controlState;
            if (!string.IsNullOrEmpty(model.Name))
                window.ControlsByName[model.Name] = controlState;
        }

        NotifyWindowChanged(window);
        return control;
    }

    public ScriptGuiControlObject GetControl(ScriptGuiWindowState window, string name)
    {
        lock (_sync)
        {
            if (window.ControlsById.TryGetValue(name, out ScriptGuiControlState? byId) ||
                window.ControlsByName.TryGetValue(name, out byId))
            {
                return byId.Object;
            }
        }
        throw new AhkException($"Control '{name}' was not found in the window.");
    }

    public string GetControlText(ScriptGuiControlState control)
    {
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            if (IsListType(model))
                return SelectedItemText(model);
            if (IsType(model, ScriptUiControlTypes.ListView))
                return ListViewSelectedText(model);
            if (IsType(model, ScriptUiControlTypes.TreeView))
                return TreeNodeText(model.Nodes, model.SelectedNodeId);
            if (IsType(model, ScriptUiControlTypes.Progress))
                return model.Position.ToString(CultureInfo.InvariantCulture);
            return model.Text;
        }
    }

    public object GetControlValue(ScriptGuiControlState control)
    {
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            if (IsToggleType(model))
                return model.Checked ? 1L : 0L;
            if (IsType(model, ScriptUiControlTypes.Progress))
                return PositionAsNumber(model.Position);
            if (IsListType(model))
                return SelectedItemText(model);
            if (IsType(model, ScriptUiControlTypes.ListView))
                return ListViewSelectedText(model);
            if (IsType(model, ScriptUiControlTypes.TreeView))
                return TreeNodeText(model.Nodes, model.SelectedNodeId);
            return model.Text;
        }
    }

    public long GetControlEnabled(ScriptGuiControlState control)
    {
        lock (_sync)
        {
            return control.Model.Enabled ? 1L : 0L;
        }
    }

    public long GetControlVisible(ScriptGuiControlState control)
    {
        lock (_sync)
        {
            return control.Model.Visible ? 1L : 0L;
        }
    }

    public string GetControlName(ScriptGuiControlState control)
    {
        lock (_sync)
        {
            return string.IsNullOrEmpty(control.Model.Name) ? control.Model.Id : control.Model.Name;
        }
    }

    public string GetControlType(ScriptGuiControlState control)
    {
        lock (_sync)
        {
            return control.Model.Type;
        }
    }

    public void SetControlText(ScriptGuiControlState control, object? value)
    {
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            if (IsListType(model))
            {
                SelectItem(model, AhkValueOps.ToStringValue(value));
            }
            else if (IsType(model, ScriptUiControlTypes.Progress))
            {
                model.Position = ClampPosition(model, AhkValueOps.ToDouble(value));
            }
            else
            {
                model.Text = AhkValueOps.ToStringValue(value);
            }
        }
        NotifyWindowChanged(control.Window);
    }

    public void SetControlValue(ScriptGuiControlState control, object? value)
    {
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            if (IsToggleType(model))
                model.Checked = AhkValueOps.IsTruthy(value);
            else if (IsType(model, ScriptUiControlTypes.Progress))
                model.Position = ClampPosition(model, AhkValueOps.ToDouble(value));
            else if (IsListType(model))
                SelectItem(model, AhkValueOps.ToStringValue(value));
            else
                model.Text = AhkValueOps.ToStringValue(value);
        }
        NotifyWindowChanged(control.Window);
    }

    public void SetControlEnabled(ScriptGuiControlState control, bool enabled)
    {
        lock (_sync)
        {
            control.Model.Enabled = enabled;
        }
        NotifyWindowChanged(control.Window);
    }

    public void SetControlVisible(ScriptGuiControlState control, bool visible)
    {
        lock (_sync)
        {
            control.Model.Visible = visible;
        }
        NotifyWindowChanged(control.Window);
    }

    public void AddControlItems(ScriptGuiControlState control, object?[] arguments)
    {
        lock (_sync)
        {
            var items = new List<string>(control.Model.Items);
            foreach (object? argument in arguments)
            {
                if (argument is AhkArray array)
                {
                    for (int i = 1; i <= array.Length; i++)
                        items.Add(AhkValueOps.ToStringValue(array.Get(i)));
                }
                else
                {
                    items.Add(AhkValueOps.ToStringValue(argument));
                }
            }
            control.Model.Items = items;
            if (control.Model.SelectedIndex >= items.Count)
                control.Model.SelectedIndex = -1;
        }
        NotifyWindowChanged(control.Window);
    }

    public void DeleteControlItems(ScriptGuiControlState control, object?[] arguments)
    {
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            var items = new List<string>(model.Items);
            if (arguments.Length == 0)
            {
                items.Clear();
            }
            else
            {
                long index = AhkValueOps.ToInteger(arguments[0]);
                if (index < 1 || index > items.Count)
                    throw new AhkException($"Control '{model.Id}' has no item at index {index}.");
                items.RemoveAt((int)index - 1);
                if (model.SelectedIndex == index - 1)
                    model.SelectedIndex = -1;
                else if (model.SelectedIndex > index - 1)
                    model.SelectedIndex--;
            }
            model.Items = items;
            if (model.SelectedIndex >= items.Count)
                model.SelectedIndex = -1;
        }
        NotifyWindowChanged(control.Window);
    }

    public void ChooseControlIndex(ScriptGuiControlState control, object? value)
    {
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            long index = AhkValueOps.ToInteger(value);
            if (index == 0)
                model.SelectedIndex = -1;
            else if (index < 1 || index > model.Items.Count)
                throw new AhkException($"Control '{model.Id}' has no item at index {index}.");
            else
                model.SelectedIndex = (int)index - 1;
        }
        NotifyWindowChanged(control.Window);
    }

    // ----- ListView -----

    public ScriptGuiControlObject AddListViewRow(ScriptGuiControlState control, object?[] arguments)
    {
        (string options, string[] cells) = ParseListViewRowArguments(arguments);
        lock (_sync)
        {
            var rows = new List<ScriptUiListRowModel>(control.Model.Rows)
            {
                new ScriptUiListRowModel { Cells = cells },
            };
            control.Model.Rows = rows;
            if (HasOptionToken(options, "Select") || HasOptionToken(options, "Focus"))
                control.Model.SelectedIndex = rows.Count - 1;
        }
        NotifyWindowChanged(control.Window);
        return control.Object;
    }

    public ScriptGuiControlObject InsertListViewRow(ScriptGuiControlState control, object?[] arguments)
    {
        if (arguments.Length < 1)
            throw new AhkException("ListView.Insert requires a row number.");
        long rowNumber = arguments[0] is null ? 0 : AhkValueOps.ToInteger(arguments[0]);
        (string options, string[] cells) = ParseListViewRowArguments(arguments.Length > 1 ? arguments[1..] : []);
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            var rows = new List<ScriptUiListRowModel>(model.Rows);
            int index = rowNumber <= 0 || rowNumber > rows.Count ? rows.Count : (int)rowNumber - 1;
            rows.Insert(index, new ScriptUiListRowModel { Cells = cells });
            model.Rows = rows;
            if (model.SelectedIndex >= index)
                model.SelectedIndex++;
            if (HasOptionToken(options, "Select") || HasOptionToken(options, "Focus"))
                model.SelectedIndex = index;
        }
        NotifyWindowChanged(control.Window);
        return control.Object;
    }

    public ScriptGuiControlObject ModifyListViewRow(ScriptGuiControlState control, object?[] arguments)
    {
        if (arguments.Length < 1)
            throw new AhkException("ListView.Modify requires a row number.");
        long rowNumber = AhkValueOps.ToInteger(arguments[0]);
        (string options, string[] cells) = ParseListViewRowArguments(arguments.Length > 1 ? arguments[1..] : []);
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            var rows = new List<ScriptUiListRowModel>(model.Rows);
            if (rowNumber < 1 || rowNumber > rows.Count)
                throw new AhkException($"ListView has no row {rowNumber}.");
            int index = (int)rowNumber - 1;
            if (cells.Length > 0)
            {
                var merged = new List<string>(rows[index].Cells);
                for (int i = 0; i < cells.Length; i++)
                {
                    if (i < merged.Count)
                        merged[i] = cells[i];
                    else
                        merged.Add(cells[i]);
                }
                rows[index] = new ScriptUiListRowModel { Cells = merged };
                model.Rows = rows;
            }
            if (HasOptionToken(options, "Select") || HasOptionToken(options, "Focus"))
                model.SelectedIndex = index;
        }
        NotifyWindowChanged(control.Window);
        return control.Object;
    }

    public ScriptGuiControlObject DeleteListViewRow(ScriptGuiControlState control, object?[] arguments)
    {
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            var rows = new List<ScriptUiListRowModel>(model.Rows);
            if (arguments.Length == 0)
            {
                rows.Clear();
                model.SelectedIndex = -1;
            }
            else
            {
                long rowNumber = AhkValueOps.ToInteger(arguments[0]);
                if (rowNumber < 1 || rowNumber > rows.Count)
                    throw new AhkException($"ListView has no row {rowNumber}.");
                int index = (int)rowNumber - 1;
                rows.RemoveAt(index);
                if (model.SelectedIndex == index)
                    model.SelectedIndex = -1;
                else if (model.SelectedIndex > index)
                    model.SelectedIndex--;
            }
            model.Rows = rows;
        }
        NotifyWindowChanged(control.Window);
        return control.Object;
    }

    public long GetListViewRowCount(ScriptGuiControlState control)
    {
        lock (_sync)
        {
            return control.Model.Rows.Count;
        }
    }

    public string GetListViewText(ScriptGuiControlState control, object?[] arguments)
    {
        if (arguments.Length < 1)
            return string.Empty;
        long rowNumber = AhkValueOps.ToInteger(arguments[0]);
        long columnNumber = arguments.Length >= 2 && arguments[1] is not null ? AhkValueOps.ToInteger(arguments[1]) : 1;
        lock (_sync)
        {
            IReadOnlyList<ScriptUiListRowModel> rows = control.Model.Rows;
            if (rowNumber < 1 || rowNumber > rows.Count || columnNumber < 1)
                return string.Empty;
            IReadOnlyList<string> cells = rows[(int)rowNumber - 1].Cells;
            return columnNumber > cells.Count ? string.Empty : cells[(int)columnNumber - 1];
        }
    }

    public long GetListViewSelectedRow(ScriptGuiControlState control)
    {
        lock (_sync)
        {
            int index = control.Model.SelectedIndex;
            return index >= 0 && index < control.Model.Rows.Count ? index + 1L : 0L;
        }
    }

    public long GetListViewNext(ScriptGuiControlState control, object?[] arguments)
    {
        long startRow = arguments.Length >= 1 && arguments[0] is not null ? AhkValueOps.ToInteger(arguments[0]) : 0;
        string? options = arguments.Length >= 2 ? OptionalString(arguments, 1) : null;
        bool selectedOnly = HasOptionToken(options, "Selected");
        lock (_sync)
        {
            int rowCount = control.Model.Rows.Count;
            if (selectedOnly)
            {
                int index = control.Model.SelectedIndex;
                if (index < 0 || index >= rowCount)
                    return 0L;
                long rowNumber = index + 1L;
                return rowNumber > startRow ? rowNumber : 0L;
            }
            long next = startRow + 1L;
            return next >= 1 && next <= rowCount ? next : 0L;
        }
    }

    public ScriptGuiControlObject InsertListViewColumn(ScriptGuiControlState control, object?[] arguments)
    {
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            var columns = new List<string>(model.Columns);
            int position = columns.Count;
            string? title = null;

            if (arguments.Length == 1)
            {
                if (arguments[0] is not null && AhkValueOps.IsNumeric(arguments[0]))
                    position = ResolveColumnPosition(arguments[0], columns.Count);
                else if (arguments[0] is not null)
                    title = AhkValueOps.ToStringValue(arguments[0]);
            }
            else if (arguments.Length == 2)
            {
                if (arguments[0] is not null && arguments[0] is not string empty)
                    position = ResolveColumnPosition(arguments[0], columns.Count);
                string? second = OptionalString(arguments, 1);
                if (!string.IsNullOrEmpty(second))
                    title = second;
            }
            else if (arguments.Length >= 3)
            {
                position = ResolveColumnPosition(arguments[0], columns.Count);
                string? third = OptionalString(arguments, 2);
                if (!string.IsNullOrEmpty(third))
                    title = third;
            }

            if (string.IsNullOrEmpty(title))
                title = "列" + (columns.Count + 1).ToString(CultureInfo.InvariantCulture);
            columns.Insert(position, title);
            model.Columns = columns;
        }
        NotifyWindowChanged(control.Window);
        return control.Object;
    }

    public ScriptGuiControlObject ModifyListViewColumn(ScriptGuiControlState control, object?[] arguments)
    {
        if (arguments.Length < 1)
            throw new AhkException("ListView.ModifyCol requires a column number.");
        long columnNumber = AhkValueOps.ToInteger(arguments[0]);
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            var columns = new List<string>(model.Columns);
            if (columnNumber < 1 || columnNumber > columns.Count)
                throw new AhkException($"ListView has no column {columnNumber}.");
            string? title = null;
            if (arguments.Length >= 3)
                title = OptionalString(arguments, 2);
            else if (arguments.Length == 2 && arguments[1] is string candidate &&
                     candidate.Length > 0 && !AhkValueOps.IsNumeric(arguments[1]))
                title = candidate;
            if (!string.IsNullOrEmpty(title))
            {
                columns[(int)columnNumber - 1] = title;
                model.Columns = columns;
            }
        }
        NotifyWindowChanged(control.Window);
        return control.Object;
    }

    static int ResolveColumnPosition(object? value, int columnCount)
    {
        if (value is null || !AhkValueOps.IsNumeric(value))
            return columnCount;
        long number = AhkValueOps.ToInteger(value);
        if (number <= 0)
            return columnCount;
        return (int)Math.Min(number - 1, columnCount);
    }

    static (string Options, string[] Cells) ParseListViewRowArguments(object?[] arguments)
    {
        if (arguments.Length == 0)
            return (string.Empty, []);
        object? first = arguments[0];
        if (first is null)
            return (string.Empty, arguments.Skip(1).Select(item => AhkValueOps.ToStringValue(item)).ToArray());
        if (first is string { Length: 0 } && arguments.Length >= 2)
            return (string.Empty, arguments.Skip(1).Select(item => AhkValueOps.ToStringValue(item)).ToArray());
        if (first is string text && LooksLikeListViewOptions(text))
            return (text, arguments.Skip(1).Select(item => AhkValueOps.ToStringValue(item)).ToArray());
        return (string.Empty, arguments.Select(item => AhkValueOps.ToStringValue(item)).ToArray());
    }

    static bool LooksLikeListViewOptions(string text)
    {
        string trimmed = text.Trim();
        if (trimmed.Length == 0)
            return false;
        if (trimmed[0] is '+' or '-')
            return true;
        foreach (string token in trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (HasOptionToken(token, "Select") || HasOptionToken(token, "Focus") ||
                HasOptionToken(token, "Check") || HasOptionToken(token, "Checked"))
                return true;
        }
        return false;
    }

    // ----- TreeView -----

    public long AddTreeNode(ScriptGuiControlState control, object?[] arguments)
    {
        if (arguments.Length < 1)
            throw new AhkException("TreeView.Add requires a node name.");
        string text = AhkValueOps.ToStringValue(arguments[0]);
        long parentId = arguments.Length >= 2 && arguments[1] is not null ? AhkValueOps.ToInteger(arguments[1]) : 0;
        string options = arguments.Length >= 3 && arguments[2] is not null ? AhkValueOps.ToStringValue(arguments[2]) : string.Empty;
        long nodeId;
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            var node = new ScriptUiTreeNodeModel
            {
                Id = control.NextTreeNodeId++,
                Text = text,
                Expanded = HasOptionToken(options, "Expand"),
            };
            if (parentId <= 0)
            {
                model.Nodes = new List<ScriptUiTreeNodeModel>(model.Nodes) { node };
            }
            else
            {
                ScriptUiTreeNodeModel? parent = FindTreeNode(model.Nodes, parentId);
                if (parent is null)
                    throw new AhkException($"TreeView has no node with id {parentId}.");
                parent.Children = new List<ScriptUiTreeNodeModel>(parent.Children) { node };
            }
            if (HasOptionToken(options, "Select"))
                model.SelectedNodeId = (int)node.Id;
            nodeId = node.Id;
        }
        NotifyWindowChanged(control.Window);
        return nodeId;
    }

    public ScriptGuiControlObject ModifyTreeNode(ScriptGuiControlState control, object?[] arguments)
    {
        if (arguments.Length < 2)
            throw new AhkException("TreeView.Modify requires a node id and a new name.");
        long nodeId = AhkValueOps.ToInteger(arguments[0]);
        string? newName = arguments[1] is null ? null : AhkValueOps.ToStringValue(arguments[1]);
        string? options = arguments.Length >= 3 && arguments[2] is not null ? AhkValueOps.ToStringValue(arguments[2]) : null;
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            ScriptUiTreeNodeModel? node = FindTreeNode(model.Nodes, nodeId);
            if (node is null)
                throw new AhkException($"TreeView has no node with id {nodeId}.");
            if (!string.IsNullOrEmpty(newName))
                node.Text = newName;
            if (!string.IsNullOrEmpty(options))
            {
                if (HasOptionToken(options, "Expand"))
                    node.Expanded = true;
                if (HasOptionToken(options, "Collapse"))
                    node.Expanded = false;
                if (HasOptionToken(options, "Select"))
                    model.SelectedNodeId = (int)node.Id;
            }
        }
        NotifyWindowChanged(control.Window);
        return control.Object;
    }

    public ScriptGuiControlObject DeleteTreeNode(ScriptGuiControlState control, object?[] arguments)
    {
        lock (_sync)
        {
            ScriptUiControlModel model = control.Model;
            if (arguments.Length == 0)
            {
                model.Nodes = [];
                model.SelectedNodeId = 0;
            }
            else
            {
                long nodeId = AhkValueOps.ToInteger(arguments[0]);
                ScriptUiTreeNodeModel? node = FindTreeNode(model.Nodes, nodeId);
                if (node is null)
                    throw new AhkException($"TreeView has no node with id {nodeId}.");
                if (model.SelectedNodeId == nodeId || FindTreeNode(node.Children, model.SelectedNodeId) is not null)
                    model.SelectedNodeId = 0;
                bool removed = false;
                model.Nodes = RemoveTreeNode(model.Nodes, nodeId, ref removed);
                if (!removed)
                    throw new AhkException($"TreeView has no node with id {nodeId}.");
            }
        }
        NotifyWindowChanged(control.Window);
        return control.Object;
    }

    public string GetTreeNodeText(ScriptGuiControlState control, object?[] arguments)
    {
        if (arguments.Length < 1)
            return string.Empty;
        long nodeId = AhkValueOps.ToInteger(arguments[0]);
        lock (_sync)
        {
            return FindTreeNode(control.Model.Nodes, nodeId)?.Text ?? string.Empty;
        }
    }

    public long GetTreeSelection(ScriptGuiControlState control)
    {
        lock (_sync)
        {
            return control.Model.SelectedNodeId;
        }
    }

    public long GetTreeChild(ScriptGuiControlState control, object?[] arguments)
    {
        long parentId = arguments.Length >= 1 && arguments[0] is not null ? AhkValueOps.ToInteger(arguments[0]) : 0;
        long childIndex = arguments.Length >= 2 && arguments[1] is not null ? AhkValueOps.ToInteger(arguments[1]) : 1;
        lock (_sync)
        {
            IReadOnlyList<ScriptUiTreeNodeModel> children;
            if (parentId <= 0)
            {
                children = control.Model.Nodes;
            }
            else
            {
                ScriptUiTreeNodeModel? parent = FindTreeNode(control.Model.Nodes, parentId);
                if (parent is null)
                    return 0L;
                children = parent.Children;
            }
            if (childIndex < 1 || childIndex > children.Count)
                return 0L;
            return children[(int)childIndex - 1].Id;
        }
    }

    public long GetTreeParent(ScriptGuiControlState control, object?[] arguments)
    {
        if (arguments.Length < 1)
            return 0L;
        long nodeId = AhkValueOps.ToInteger(arguments[0]);
        lock (_sync)
        {
            return TryFindTreeParent(control.Model.Nodes, nodeId, 0, out long parentId) ? parentId : 0L;
        }
    }

    static ScriptUiTreeNodeModel? FindTreeNode(IEnumerable<ScriptUiTreeNodeModel> nodes, long nodeId)
    {
        if (nodeId <= 0)
            return null;
        foreach (ScriptUiTreeNodeModel node in nodes)
        {
            if (node.Id == nodeId)
                return node;
            ScriptUiTreeNodeModel? child = FindTreeNode(node.Children, nodeId);
            if (child is not null)
                return child;
        }
        return null;
    }

    static bool TryFindTreeParent(IReadOnlyList<ScriptUiTreeNodeModel> nodes, long nodeId, long parentId, out long foundParent)
    {
        foreach (ScriptUiTreeNodeModel node in nodes)
        {
            if (node.Id == nodeId)
            {
                foundParent = parentId;
                return true;
            }
            if (TryFindTreeParent(node.Children, nodeId, node.Id, out foundParent))
                return true;
        }
        foundParent = 0;
        return false;
    }

    static IReadOnlyList<ScriptUiTreeNodeModel> RemoveTreeNode(IReadOnlyList<ScriptUiTreeNodeModel> nodes, long nodeId, ref bool removed)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].Id != nodeId)
                continue;
            var copy = new List<ScriptUiTreeNodeModel>(nodes);
            copy.RemoveAt(i);
            removed = true;
            return copy;
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            ScriptUiTreeNodeModel node = nodes[i];
            if (node.Children.Count == 0)
                continue;
            IReadOnlyList<ScriptUiTreeNodeModel> updated = RemoveTreeNode(node.Children, nodeId, ref removed);
            if (!removed)
                continue;
            node.Children = updated;
            return nodes;
        }

        return nodes;
    }

    public void RegisterWindowEvent(ScriptGuiWindowState window, string eventName, object? callback, object? addRemove)
    {
        string normalized = NormalizeEventName(eventName, WindowEventNames, "Window");
        AhkFunction? handler = ResolveHandler(callback, addRemove);
        lock (_sync)
        {
            if (handler is null)
                window.Handlers.Remove(normalized);
            else
                window.Handlers[normalized] = handler;
        }
    }

    public void RegisterControlEvent(ScriptGuiControlState control, string eventName, object? callback, object? addRemove)
    {
        string normalized = NormalizeEventName(eventName, ControlEventNames, "Control");
        AhkFunction? handler = ResolveHandler(callback, addRemove);
        lock (_sync)
        {
            if (handler is null)
                control.Handlers.Remove(normalized);
            else
                control.Handlers[normalized] = handler;
        }
    }

    AhkFunction? ResolveHandler(object? callback, object? addRemove)
    {
        if (addRemove is not null && !AhkValueOps.IsTruthy(addRemove))
            return null;
        if (callback is null)
            return null;
        if (callback is string text && text.Length == 0)
            return null;
        if (callback is long integer && integer == 0)
            return null;
        return _interpreter.ResolveCallback(callback);
    }

    public AhkObject Submit(ScriptGuiWindowState state, object?[] arguments)
    {
        var result = new AhkObject();
        lock (_sync)
        {
            foreach (ScriptGuiControlState control in state.Controls)
            {
                string key = string.IsNullOrEmpty(control.Model.Name) ? control.Model.Id : control.Model.Name;
                result.SetProperty(key, ValueStringLocked(control.Model));
            }
        }

        if (arguments.Length > 0 && AhkValueOps.IsTruthy(arguments[0]))
            HideWindow(state);

        return result;
    }

    // ----- Menus -----

    public void AddMenuItem(ScriptGuiMenuState menu, object?[] arguments)
    {
        if (arguments.Length == 0 || arguments[0] is null || (arguments[0] is string blank && blank.Length == 0))
        {
            lock (_sync)
            {
                menu.Items.Add(new ScriptUiMenuItemModel
                {
                    Id = "sep" + (_nextMenuItemId++).ToString(CultureInfo.InvariantCulture),
                    IsSeparator = true,
                });
            }
            NotifyMenuChanged(menu);
            return;
        }

        string name = AhkValueOps.ToStringValue(arguments[0]);
        object? target = arguments.Length >= 2 ? arguments[1] : null;
        string? options = arguments.Length >= 3 ? OptionalString(arguments, 2) : null;

        ScriptGuiMenuState? submenuState = null;
        if (target is ScriptGuiMenuObject submenuObject)
        {
            submenuState = submenuObject.State;
            if (ReferenceEquals(submenuState, menu))
                throw new AhkException("A menu cannot be added as its own submenu.");
        }

        AhkFunction? handler = null;
        bool clearHandler = false;
        if (submenuState is null && target is not null)
        {
            string? callbackName = target as string;
            bool remove = callbackName is { Length: 0 } ||
                          (callbackName is null && target is long integer && integer == 0);
            if (remove)
                clearHandler = true;
            else
                handler = _interpreter.ResolveCallback(target);
        }

        lock (_sync)
        {
            ScriptUiMenuItemModel? existing = FindMenuItemByName(menu, name);
            string itemId;
            if (existing is null)
            {
                itemId = "item" + (_nextMenuItemId++).ToString(CultureInfo.InvariantCulture);
                existing = new ScriptUiMenuItemModel { Id = itemId, Text = name };
                menu.Items.Add(existing);
            }
            else
            {
                itemId = existing.Id;
            }

            if (clearHandler)
                menu.Handlers.Remove(itemId);
            if (handler is not null)
            {
                menu.Handlers[itemId] = handler;
                RemoveSubmenuLocked(menu, itemId);
            }
            if (submenuState is not null)
            {
                RemoveSubmenuLocked(menu, itemId);
                menu.Handlers.Remove(itemId);
                menu.Submenus[itemId] = submenuState;
                submenuState.Parent = menu;
            }
            ApplyMenuItemOptionsLocked(existing, options);
        }
        NotifyMenuChanged(menu);
    }

    public void RemoveMenuItem(ScriptGuiMenuState menu, string nameOrId)
    {
        lock (_sync)
        {
            ScriptUiMenuItemModel? existing = FindMenuItemByName(menu, nameOrId);
            if (existing is null)
                return;
            menu.Items.Remove(existing);
            menu.Handlers.Remove(existing.Id);
            RemoveSubmenuLocked(menu, existing.Id);
        }
        NotifyMenuChanged(menu);
    }

    public void DeleteMenu(ScriptGuiMenuState menu)
    {
        bool closeHost;
        ScriptGuiMenuState? parent = null;
        lock (_sync)
        {
            if (menu.Parent is { } owner)
            {
                parent = owner;
                foreach (KeyValuePair<string, ScriptGuiMenuState> entry in owner.Submenus)
                {
                    if (!ReferenceEquals(entry.Value, menu))
                        continue;
                    owner.Items.RemoveAll(item => item.Id == entry.Key);
                    owner.Handlers.Remove(entry.Key);
                    owner.Submenus.Remove(entry.Key);
                    break;
                }
            }
            foreach (ScriptGuiMenuState sub in menu.Submenus.Values)
            {
                if (ReferenceEquals(sub.Parent, menu))
                    sub.Parent = null;
            }
            menu.Submenus.Clear();
            menu.Parent = null;
            menu.AttachedWindow = null;
            menu.Items.Clear();
            menu.Handlers.Clear();
            closeHost = menu.Shown;
            menu.Shown = false;
        }
        if (closeHost)
            _host?.CloseMenu(menu.Id);
        if (parent is not null)
            NotifyMenuChanged(parent);
    }

    public void SetMenuItemChecked(ScriptGuiMenuState menu, string nameOrId, bool isChecked)
    {
        lock (_sync)
        {
            ScriptUiMenuItemModel? item = FindMenuItemRecursive(menu, nameOrId);
            if (item is null)
                throw new AhkException($"Menu has no item '{nameOrId}'.");
            item.IsChecked = isChecked;
        }
        NotifyMenuChanged(menu);
    }

    public void SetMenuItemEnabled(ScriptGuiMenuState menu, string nameOrId, bool isEnabled)
    {
        lock (_sync)
        {
            ScriptUiMenuItemModel? item = FindMenuItemRecursive(menu, nameOrId);
            if (item is null)
                throw new AhkException($"Menu has no item '{nameOrId}'.");
            item.IsEnabled = isEnabled;
        }
        NotifyMenuChanged(menu);
    }

    static ScriptUiMenuItemModel? FindMenuItemByName(ScriptGuiMenuState menu, string nameOrId)
    {
        foreach (ScriptUiMenuItemModel item in menu.Items)
        {
            if (item.IsSeparator)
                continue;
            if (item.Id.Equals(nameOrId, StringComparison.OrdinalIgnoreCase) ||
                item.Text.Equals(nameOrId, StringComparison.OrdinalIgnoreCase) ||
                StripMenuAccelerator(item.Text).Equals(nameOrId, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }
        return null;
    }

    ScriptUiMenuItemModel? FindMenuItemRecursive(ScriptGuiMenuState menu, string nameOrId)
    {
        ScriptUiMenuItemModel? found = FindMenuItemByName(menu, nameOrId);
        if (found is not null)
            return found;
        foreach (ScriptGuiMenuState sub in menu.Submenus.Values)
        {
            found = FindMenuItemRecursive(sub, nameOrId);
            if (found is not null)
                return found;
        }
        return null;
    }

    static void RemoveSubmenuLocked(ScriptGuiMenuState menu, string itemId)
    {
        if (menu.Submenus.Remove(itemId, out ScriptGuiMenuState? submenu) && ReferenceEquals(submenu.Parent, menu))
            submenu.Parent = null;
    }

    static void ApplyMenuItemOptionsLocked(ScriptUiMenuItemModel item, string? options)
    {
        if (string.IsNullOrWhiteSpace(options))
            return;
        foreach (string raw in options.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string token = raw.Trim().TrimStart('+', '-');
            if (token.Equals("Check", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("Checked", StringComparison.OrdinalIgnoreCase))
            {
                item.IsChecked = true;
            }
            else if (token.Equals("Uncheck", StringComparison.OrdinalIgnoreCase) ||
                     token.Equals("Unchecked", StringComparison.OrdinalIgnoreCase))
            {
                item.IsChecked = false;
            }
            else if (token.Equals("Disable", StringComparison.OrdinalIgnoreCase) ||
                     token.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
            {
                item.IsEnabled = false;
            }
            else if (token.Equals("Enable", StringComparison.OrdinalIgnoreCase) ||
                     token.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
            {
                item.IsEnabled = true;
            }
        }
    }

    public void ShowMenu(ScriptGuiMenuState menu, int x, int y)
    {
        if (menu.IsMenuBar)
            throw new AhkException("A menu bar cannot be shown as a popup menu.");
        IScriptGuiHost host = _host ?? throw new AhkException("Script GUI host is not available.");
        ScriptUiMenuModel snapshot;
        lock (_sync)
        {
            if (menu.Items.Count == 0)
                throw new AhkException("The menu has no items to show.");
            snapshot = SnapshotMenuLocked(menu);
            menu.Shown = true;
        }
        host.ShowMenu(snapshot, x, y, PostEvent);
    }

    public void HideMenu(ScriptGuiMenuState menu)
    {
        bool closeHost;
        lock (_sync)
        {
            closeHost = menu.Shown;
            menu.Shown = false;
        }
        if (closeHost)
            _host?.CloseMenu(menu.Id);
    }

    // ----- Event queue and pump -----

    public void PostEvent(ScriptUiEvent e)
    {
        lock (_sync)
        {
            ApplyEventLocked(e);
        }
        _queue.Enqueue(e);
        _signal.Release();
    }

    public void Sleep(int milliseconds)
    {
        CancellationToken token = _interpreter.CancellationToken;
        if (milliseconds <= 0)
        {
            PumpPending();
            return;
        }

        long start = Environment.TickCount64;
        PumpPending();
        while (true)
        {
            token.ThrowIfCancellationRequested();
            long remaining = milliseconds - (Environment.TickCount64 - start);
            if (remaining <= 0)
                break;
            if (_signal.Wait((int)Math.Min(remaining, int.MaxValue), token))
                PumpPending();
        }
        PumpPending();
    }

    public void PumpPending()
    {
        while (_queue.TryDequeue(out ScriptUiEvent? e))
            DispatchEvent(e);
    }

    public void RunEventLoop()
    {
        while (HasGuestWindows)
        {
            _interpreter.CancellationToken.ThrowIfCancellationRequested();
            if (!_queue.TryDequeue(out ScriptUiEvent? e))
            {
                _signal.Wait(_interpreter.CancellationToken);
                if (!_queue.TryDequeue(out e))
                    continue;
            }
            DispatchEvent(e);
        }
    }

    public void CloseAll()
    {
        IScriptGuiHost? host = _host;
        if (host is null)
            return;

        List<string> windowIds = [];
        List<string> menuIds = [];
        lock (_sync)
        {
            foreach (ScriptGuiWindowState state in _windows.Values)
            {
                state.IsShown = false;
                state.Model.Visible = false;
                if (state.HostOpen)
                {
                    state.HostOpen = false;
                    windowIds.Add(state.Id);
                }
            }
            foreach (ScriptGuiMenuState menu in _menus.Values)
            {
                if (menu.Shown)
                {
                    menu.Shown = false;
                    menuIds.Add(menu.Id);
                }
            }
        }

        foreach (string windowId in windowIds)
        {
            try
            {
                host.CloseWindow(windowId);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
            }
        }
        foreach (string menuId in menuIds)
        {
            try
            {
                host.CloseMenu(menuId);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
            }
        }
    }

    void ApplyEventLocked(ScriptUiEvent e)
    {
        if (string.IsNullOrEmpty(e.WindowId) || string.IsNullOrEmpty(e.ControlId))
            return;
        if (!_windows.TryGetValue(e.WindowId, out ScriptGuiWindowState? window))
            return;
        if (!window.ControlsById.TryGetValue(e.ControlId, out ScriptGuiControlState? control))
            return;

        ScriptUiControlModel model = control.Model;
        if (string.Equals(e.EventName, "Change", StringComparison.OrdinalIgnoreCase))
        {
            if (IsType(model, ScriptUiControlTypes.Edit))
            {
                model.Text = e.Value ?? string.Empty;
            }
            else if (IsToggleType(model))
            {
                model.Checked = ParseBoolFlag(e.Value);
            }
            else if (IsListType(model))
            {
                int index = e.Index ?? -1;
                if (index < -1 || index >= model.Items.Count)
                    index = -1;
                if (index < 0 && !string.IsNullOrEmpty(e.Value))
                    index = FindItemIndex(model.Items, e.Value!);
                model.SelectedIndex = index;
            }
            else if (IsType(model, ScriptUiControlTypes.ListView))
            {
                int index = e.Index ?? -1;
                model.SelectedIndex = index >= 0 && index < model.Rows.Count ? index : -1;
            }
            return;
        }

        if (IsType(model, ScriptUiControlTypes.ListView) &&
            string.Equals(e.EventName, "ItemSelect", StringComparison.OrdinalIgnoreCase))
        {
            int index = e.Index ?? -1;
            model.SelectedIndex = index >= 0 && index < model.Rows.Count ? index : -1;
            return;
        }

        if (!IsType(model, ScriptUiControlTypes.TreeView))
            return;

        if (string.Equals(e.EventName, "ItemSelect", StringComparison.OrdinalIgnoreCase))
        {
            int nodeId = e.Index ?? ParseNodeId(e.Value);
            model.SelectedNodeId = FindTreeNode(model.Nodes, nodeId) is not null ? nodeId : 0;
        }
        else if (string.Equals(e.EventName, "ItemExpand", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(e.EventName, "ItemCollapse", StringComparison.OrdinalIgnoreCase))
        {
            int nodeId = e.Index ?? ParseNodeId(e.Value);
            ScriptUiTreeNodeModel? node = FindTreeNode(model.Nodes, nodeId);
            if (node is not null)
                node.Expanded = string.Equals(e.EventName, "ItemExpand", StringComparison.OrdinalIgnoreCase);
        }
    }

    static int ParseNodeId(string? value)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) ? id : 0;
    }

    void DispatchEvent(ScriptUiEvent e)
    {
        ScriptGuiWindowObject? windowObject = null;
        ScriptGuiControlObject? controlObject = null;
        ScriptGuiControlState? controlState = null;
        ScriptGuiMenuState? menuState = null;
        ScriptGuiMenuState? menuOwner = null;
        ScriptUiMenuItemModel? menuItem = null;
        AhkFunction? handler = null;
        bool isMenu = false;
        bool closeMenuHost = false;

        lock (_sync)
        {
            if (_menus.TryGetValue(e.WindowId, out ScriptGuiMenuState? menu))
            {
                isMenu = true;
                menuState = menu;
                if (!string.IsNullOrEmpty(e.ControlId))
                    menuItem = FindMenuItemWithHandlerLocked(menu, e.ControlId, out menuOwner, out handler);
                if (string.Equals(e.EventName, "Close", StringComparison.OrdinalIgnoreCase) || menuItem is not null)
                {
                    menu.Shown = false;
                    closeMenuHost = true;
                }
            }
            else if (_windows.TryGetValue(e.WindowId, out ScriptGuiWindowState? window))
            {
                windowObject = window.Object;
                if (string.IsNullOrEmpty(e.ControlId))
                {
                    window.Handlers.TryGetValue(e.EventName, out handler);
                }
                else if (window.ControlsById.TryGetValue(e.ControlId, out ScriptGuiControlState? control))
                {
                    controlState = control;
                    controlObject = control.Object;
                    bool found = control.Handlers.TryGetValue(e.EventName, out handler);
                    if (!found && string.Equals(e.EventName, "DoubleClick", StringComparison.OrdinalIgnoreCase))
                        found = control.Handlers.TryGetValue("ItemActivate", out handler);
                    else if (!found && string.Equals(e.EventName, "ItemActivate", StringComparison.OrdinalIgnoreCase))
                        found = control.Handlers.TryGetValue("DoubleClick", out handler);
                    if (!found)
                    {
                        found = window.CommandHandlers.TryGetValue(e.EventName, out handler);
                        if (!found &&
                            (string.Equals(e.EventName, "DoubleClick", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(e.EventName, "ItemActivate", StringComparison.OrdinalIgnoreCase)))
                        {
                            found = window.CommandHandlers.TryGetValue("ItemActivate", out handler) ||
                                    window.CommandHandlers.TryGetValue("DoubleClick", out handler);
                        }
                    }
                }
            }
            else
            {
                return;
            }
        }

        if (isMenu)
        {
            if (closeMenuHost && menuState is not null)
                _host?.CloseMenu(menuState.Id);
            if (handler is null || menuState is null || menuItem is null || menuOwner is null)
                return;
            int position = menuOwner.Items.IndexOf(menuItem) + 1;
            _interpreter.InvokeCallback(handler, [menuItem.Text, (long)position, menuOwner.Object]);
            return;
        }

        if (controlState is not null)
        {
            if (handler is null || controlObject is null)
                return;
            string info = BuildControlEventInfoLocked(controlState.Model, e);
            _interpreter.InvokeCallback(handler, [controlObject, info]);
            return;
        }

        if (e.EventName.Equals("Close", StringComparison.OrdinalIgnoreCase))
        {
            object? result = null;
            if (handler is not null && windowObject is not null)
                result = _interpreter.InvokeCallback(handler, [windowObject, "Close"]);
            if (AhkValueOps.IsTruthy(result))
                return;
            CloseWindowFromEvent(e.WindowId);
            return;
        }

        if (handler is not null && windowObject is not null)
            _interpreter.InvokeCallback(handler, [windowObject, e.EventName]);
    }

    static ScriptUiMenuItemModel? FindMenuItemWithHandlerLocked(
        ScriptGuiMenuState menu,
        string itemId,
        out ScriptGuiMenuState? owner,
        out AhkFunction? handler)
    {
        foreach (ScriptUiMenuItemModel item in menu.Items)
        {
            if (!item.Id.Equals(itemId, StringComparison.OrdinalIgnoreCase))
                continue;
            owner = menu;
            menu.Handlers.TryGetValue(item.Id, out handler);
            return item;
        }

        foreach (ScriptGuiMenuState submenu in menu.Submenus.Values)
        {
            ScriptUiMenuItemModel? found = FindMenuItemWithHandlerLocked(submenu, itemId, out owner, out handler);
            if (found is not null)
                return found;
        }

        owner = null;
        handler = null;
        return null;
    }

    static string BuildControlEventInfoLocked(ScriptUiControlModel model, ScriptUiEvent e)
    {
        if (string.Equals(e.EventName, "Change", StringComparison.OrdinalIgnoreCase))
            return ValueStringLocked(model);
        if (e.Value is not null)
            return e.Value;
        if (IsType(model, ScriptUiControlTypes.ListView))
        {
            if (string.Equals(e.EventName, "ColClick", StringComparison.OrdinalIgnoreCase))
                return e.Column.HasValue ? (e.Column.Value + 1).ToString(CultureInfo.InvariantCulture) : "0";
            if (e.Index.HasValue)
                return (e.Index.Value + 1).ToString(CultureInfo.InvariantCulture);
        }
        if (IsType(model, ScriptUiControlTypes.TreeView) && e.Index.HasValue)
            return e.Index.Value.ToString(CultureInfo.InvariantCulture);
        return e.EventName;
    }

    void CloseWindowFromEvent(string windowId)
    {
        bool closeHost;
        lock (_sync)
        {
            if (!_windows.TryGetValue(windowId, out ScriptGuiWindowState? state))
                return;
            state.Model.Visible = false;
            state.IsShown = false;
            closeHost = state.HostOpen;
            state.HostOpen = false;
        }

        if (closeHost)
            _host?.CloseWindow(windowId);
    }

    void NotifyWindowChanged(ScriptGuiWindowState state)
    {
        IScriptGuiHost? host = _host;
        if (host is null)
            return;

        ScriptUiWindowModel? snapshot = null;
        lock (_sync)
        {
            if (!state.IsShown || !state.HostOpen || state.Destroyed)
                return;
            snapshot = SnapshotLocked(state);
        }

        host.UpdateWindow(snapshot);
    }

    void NotifyMenuChanged(ScriptGuiMenuState menu)
    {
        ScriptGuiWindowState? window = null;
        ScriptGuiMenuState? current = menu;
        int guard = 0;
        while (current is not null && window is null && guard++ < 64)
        {
            window = current.AttachedWindow;
            current = current.Parent;
        }
        if (window is not null)
            NotifyWindowChanged(window);
    }

    ScriptUiWindowModel SnapshotLocked(ScriptGuiWindowState state)
    {
        ScriptUiWindowModel model = state.Model;
        return new ScriptUiWindowModel
        {
            Id = model.Id,
            Title = model.Title,
            Width = model.Width,
            Height = model.Height,
            X = model.X,
            Y = model.Y,
            Resizable = model.Resizable,
            AlwaysOnTop = model.AlwaysOnTop,
            Visible = model.Visible,
            Controls = state.Controls.Select(control => control.Model.Clone()).ToArray(),
            MenuBar = state.MenuBarState is null ? null : SnapshotMenuLocked(state.MenuBarState),
        };
    }

    ScriptUiMenuModel SnapshotMenuLocked(ScriptGuiMenuState menu)
    {
        var items = new List<ScriptUiMenuItemModel>(menu.Items.Count);
        foreach (ScriptUiMenuItemModel item in menu.Items)
        {
            ScriptUiMenuItemModel copy = item.Clone();
            if (menu.Submenus.TryGetValue(item.Id, out ScriptGuiMenuState? submenu))
                copy.Submenu = SnapshotMenuLocked(submenu);
            items.Add(copy);
        }
        return new ScriptUiMenuModel
        {
            Id = menu.Id,
            Items = items,
        };
    }

    // ----- Helpers -----

    static string NormalizeEventName(string eventName, string[] supported, string scope)
    {
        string trimmed = (eventName ?? string.Empty).Trim();
        foreach (string candidate in supported)
        {
            if (trimmed.Equals(candidate, StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        throw new AhkException($"{scope} event '{eventName}' is not supported. Supported events: {string.Join(", ", supported)}.");
    }

    // OnCommand/OnNotify accept friendly event names, single-letter notify codes or numeric/hex codes.
    static readonly Dictionary<string, string[]> NotifyCodeMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Click"] = ["Click"],
        ["Change"] = ["Change"],
        ["DoubleClick"] = ["DoubleClick", "ItemActivate"],
        ["DblClick"] = ["DoubleClick", "ItemActivate"],
        ["Focus"] = ["Focus"],
        ["LoseFocus"] = ["LoseFocus"],
        ["ItemSelect"] = ["ItemSelect"],
        ["Select"] = ["ItemSelect"],
        ["ItemActivate"] = ["ItemActivate", "DoubleClick"],
        ["Activate"] = ["ItemActivate", "DoubleClick"],
        ["ColClick"] = ["ColClick"],
        ["ItemExpand"] = ["ItemExpand"],
        ["Expand"] = ["ItemExpand"],
        ["ItemCollapse"] = ["ItemCollapse"],
        ["Collapse"] = ["ItemCollapse"],
        ["Close"] = ["Close"],
        ["Escape"] = ["Escape"],
        ["Size"] = ["Size"],
        // Single-letter notify codes used by AHK docs.
        ["A"] = ["ItemActivate", "DoubleClick"],
        ["C"] = ["ColClick", "ItemCollapse"],
        ["D"] = ["ItemSelect", "DoubleClick"],
        ["E"] = ["ItemExpand"],
        ["S"] = ["ItemSelect"],
        ["F"] = ["Focus"],
    };

    static string[] MapNotifyEventNames(string eventNameOrCode)
    {
        string trimmed = (eventNameOrCode ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            throw new AhkException("OnCommand/OnNotify requires an event name or notification code.");
        if (NotifyCodeMap.TryGetValue(trimmed, out string[]? names))
            return names;

        long number;
        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (!long.TryParse(trimmed.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out number))
                throw new AhkException($"Unknown notification code '{eventNameOrCode}'.");
        }
        else if (!long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            throw new AhkException($"Unknown notification code or event '{eventNameOrCode}'.");
        }

        int code = unchecked((int)number);
        return code switch
        {
            0 => ["Click"],                          // BN_CLICKED
            1 => ["Change"],                         // LBN_SELCHANGE / CBN_SELCHANGE
            2 => ["DoubleClick", "ItemActivate"],    // LBN_DBLCLK / CBN_DBLCLK
            4 => ["Focus"],                          // CBN_SETFOCUS
            5 => ["LoseFocus"],                      // LBN_KILLFOCUS
            256 => ["Focus"],                        // EN_SETFOCUS (0x100)
            512 => ["LoseFocus"],                    // EN_KILLFOCUS (0x200)
            768 => ["Change"],                       // EN_CHANGE (0x300)
            -101 => ["Change"],                      // LVN_ITEMCHANGED (0xFFFFFF9B)
            -108 => ["ColClick"],                    // LVN_COLUMNCLICK (0xFFFFFF94)
            -114 => ["ItemActivate"],                // LVN_ITEMACTIVATE (0xFFFFFF8E)
            -402 => ["ItemSelect"],                  // TVN_SELCHANGED (0xFFFFFE6E)
            -405 or -406 => ["ItemExpand"],          // TVN_ITEMEXPANDING / TVN_ITEMEXPANDED
            _ => throw new AhkException($"Unknown notification code or event '{eventNameOrCode}'."),
        };
    }

    static bool HasOptionToken(string? options, string token)
    {
        if (string.IsNullOrWhiteSpace(options))
            return false;
        foreach (string raw in options.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string part = raw.Trim().TrimStart('+', '-');
            if (part.Equals(token, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    static string? OptionalString(object?[] arguments, int index)
    {
        if (index >= arguments.Length || arguments[index] is null)
            return null;
        return AhkValueOps.ToStringValue(arguments[index]);
    }

    static string ListViewSelectedText(ScriptUiControlModel model)
    {
        int index = model.SelectedIndex;
        if (index < 0 || index >= model.Rows.Count)
            return string.Empty;
        IReadOnlyList<string> cells = model.Rows[index].Cells;
        return cells.Count > 0 ? cells[0] : string.Empty;
    }

    static string TreeNodeText(IEnumerable<ScriptUiTreeNodeModel> nodes, int nodeId)
    {
        if (nodeId <= 0)
            return string.Empty;
        return FindTreeNode(nodes, nodeId)?.Text ?? string.Empty;
    }

    static void ApplyWindowOptions(ScriptUiWindowModel model, string? options)
    {
        if (string.IsNullOrWhiteSpace(options))
            return;

        foreach (string raw in options.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string token = raw.Trim();
            if (token.Equals("+Resize", StringComparison.OrdinalIgnoreCase))
                model.Resizable = true;
            else if (token.Equals("-Resize", StringComparison.OrdinalIgnoreCase))
                model.Resizable = false;
            else if (token.Equals("+AlwaysOnTop", StringComparison.OrdinalIgnoreCase))
                model.AlwaysOnTop = true;
            else if (token.Equals("-AlwaysOnTop", StringComparison.OrdinalIgnoreCase))
                model.AlwaysOnTop = false;
        }
    }

    static void ApplyShowOptions(ScriptUiWindowModel model, string? options)
    {
        if (string.IsNullOrWhiteSpace(options))
            return;

        foreach (string raw in options.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string token = raw.Trim();
            if (TryParseIntOption(token, 'w', 'W', out int width) && width > 0)
                model.Width = width;
            else if (TryParseIntOption(token, 'h', 'H', out int height) && height > 0)
                model.Height = height;
            else if (TryParseIntOption(token, 'x', 'X', out int x))
                model.X = x;
            else if (TryParseIntOption(token, 'y', 'Y', out int y))
                model.Y = y;
        }
    }

    static void ApplyControlOptions(ScriptUiControlModel model, string? options)
    {
        if (string.IsNullOrWhiteSpace(options))
            return;

        foreach (string raw in options.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string token = raw.Trim();
            if (token.Length == 0 || token[0] is '+' or '-')
                continue;

            if (token[0] is 'v' or 'V' && token.Length > 1)
            {
                model.Name = token[1..];
                continue;
            }
            if (TryParseIntOption(token, 'w', 'W', out int width))
            {
                model.Width = width;
                continue;
            }
            if (TryParseIntOption(token, 'h', 'H', out int height))
            {
                model.Height = height;
                continue;
            }
            if (TryParseIntOption(token, 'x', 'X', out int x))
            {
                model.X = x;
                continue;
            }
            if (TryParseIntOption(token, 'y', 'Y', out int y))
            {
                model.Y = y;
                continue;
            }
            if (token.StartsWith("Choose", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(token[6..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int choose) &&
                choose > 0)
            {
                model.SelectedIndex = choose - 1;
                continue;
            }
            if (token.StartsWith("Range", StringComparison.OrdinalIgnoreCase))
            {
                string range = token[5..];
                int dash = range.IndexOf('-', 1);
                if (dash > 0 &&
                    double.TryParse(range[..dash], NumberStyles.Float, CultureInfo.InvariantCulture, out double min) &&
                    double.TryParse(range[(dash + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out double max))
                {
                    model.Min = min;
                    model.Max = max;
                }
                continue;
            }
            if (token.Equals("Checked", StringComparison.OrdinalIgnoreCase))
            {
                model.Checked = true;
            }
            else if (token.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
            {
                model.Enabled = false;
            }
            else if (token.Equals("Hidden", StringComparison.OrdinalIgnoreCase))
            {
                model.Visible = false;
            }
            else if (token.Equals("ReadOnly", StringComparison.OrdinalIgnoreCase))
            {
                model.ReadOnly = true;
            }
            else if (token.Equals("Password", StringComparison.OrdinalIgnoreCase))
            {
                model.Password = true;
            }
            else if (token.Equals("Multi", StringComparison.OrdinalIgnoreCase))
            {
                model.MultiLine = true;
            }
            else if (token.Equals("Selectable", StringComparison.OrdinalIgnoreCase))
            {
                model.Selectable = true;
            }
        }
    }

    static bool TryParseIntOption(string token, char lower, char upper, out int value)
    {
        value = 0;
        if (token.Length < 2 || (token[0] != lower && token[0] != upper))
            return false;
        return int.TryParse(token.AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    static bool IsType(ScriptUiControlModel model, string type) =>
        model.Type.Equals(type, StringComparison.OrdinalIgnoreCase);

    static bool IsToggleType(ScriptUiControlModel model) =>
        IsType(model, ScriptUiControlTypes.CheckBox) || IsType(model, ScriptUiControlTypes.Radio);

    static bool IsListType(ScriptUiControlModel model) =>
        IsType(model, ScriptUiControlTypes.DropDownList) ||
        IsType(model, ScriptUiControlTypes.ComboBox) ||
        IsType(model, ScriptUiControlTypes.ListBox);

    static string ValueStringLocked(ScriptUiControlModel model)
    {
        if (IsToggleType(model))
            return model.Checked ? "1" : "0";
        if (IsType(model, ScriptUiControlTypes.Progress))
            return model.Position.ToString(CultureInfo.InvariantCulture);
        if (IsListType(model))
            return SelectedItemText(model);
        if (IsType(model, ScriptUiControlTypes.ListView))
            return ListViewSelectedText(model);
        if (IsType(model, ScriptUiControlTypes.TreeView))
            return TreeNodeText(model.Nodes, model.SelectedNodeId);
        return model.Text;
    }

    static string SelectedItemText(ScriptUiControlModel model)
    {
        int index = model.SelectedIndex;
        return index >= 0 && index < model.Items.Count ? model.Items[index] : string.Empty;
    }

    static void SelectItem(ScriptUiControlModel model, string text)
    {
        if (text.Length == 0)
        {
            model.SelectedIndex = -1;
            return;
        }

        int index = FindItemIndex(model.Items, text);
        if (index < 0 &&
            long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long numeric) &&
            numeric >= 1 && numeric <= model.Items.Count)
        {
            index = (int)numeric - 1;
        }

        if (index < 0)
            throw new AhkException($"Item \"{text}\" was not found in control '{model.Id}'.");
        model.SelectedIndex = index;
    }

    static int FindItemIndex(IReadOnlyList<string> items, string text)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Equals(text, StringComparison.Ordinal))
                return i;
        }
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Equals(text, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    static double ClampPosition(ScriptUiControlModel model, double value)
    {
        if (double.IsNaN(value))
            return model.Min;
        double max = model.Max < model.Min ? model.Min : model.Max;
        return Math.Clamp(value, model.Min, max);
    }

    static object PositionAsNumber(double position)
    {
        if (Math.Truncate(position) == position && position >= long.MinValue && position <= long.MaxValue)
            return (long)position;
        return position;
    }

    static bool ParseBoolFlag(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return false;
        return value.Equals("1", StringComparison.Ordinal) ||
               value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("on", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("checked", StringComparison.OrdinalIgnoreCase);
    }

    static string StripMenuAccelerator(string text) => text.Replace("&", string.Empty, StringComparison.Ordinal);
}

internal sealed class ScriptGuiWindowObject : IAhkDynamicObject
{
    readonly ScriptGuiManager _manager;
    readonly ScriptGuiWindowState _state;

    public ScriptGuiWindowObject(ScriptGuiManager manager, ScriptGuiWindowState state)
    {
        _manager = manager;
        _state = state;
    }

    public object? GetMember(string name)
    {
        if (name.Equals("Title", StringComparison.OrdinalIgnoreCase))
            return _manager.GetWindowTitle(_state);
        if (name.Equals("MenuBar", StringComparison.OrdinalIgnoreCase))
            return _manager.GetWindowMenuBar(_state) ?? (object)string.Empty;
        throw new AhkException($"Window has no property '{name}'.");
    }

    public void SetMember(string name, object? value)
    {
        if (name.Equals("Title", StringComparison.OrdinalIgnoreCase))
        {
            _manager.SetWindowTitle(_state, AhkValueOps.ToStringValue(value));
            return;
        }
        if (name.Equals("MenuBar", StringComparison.OrdinalIgnoreCase))
        {
            _manager.SetWindowMenuBar(_state, value);
            return;
        }
        throw new AhkException($"Window has no property '{name}'.");
    }

    public object? InvokeMember(string name, object?[] arguments)
    {
        if (name.Equals("Add", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Gui.Add requires a control type.");
            string type = AhkValueOps.ToStringValue(arguments[0]);
            return _manager.AddControl(
                _state,
                type,
                GetOptionalString(arguments, 1),
                arguments.Length >= 3 ? arguments[2] : null);
        }

        if (name.Length > 3 && name.StartsWith("Add", StringComparison.OrdinalIgnoreCase))
        {
            string suffix = name[3..];
            if (ScriptUiControlTypes.IsBuiltin(suffix))
            {
                string type = ScriptUiControlTypes.Normalize(suffix);
                return _manager.AddControl(
                    _state,
                    type,
                    GetOptionalString(arguments, 0),
                    arguments.Length >= 2 ? arguments[1] : null);
            }
        }

        if (name.Equals("Show", StringComparison.OrdinalIgnoreCase))
        {
            _manager.ShowWindow(_state, GetOptionalString(arguments, 0));
            return this;
        }

        if (name.Equals("Hide", StringComparison.OrdinalIgnoreCase))
        {
            _manager.HideWindow(_state);
            return this;
        }

        if (name.Equals("Destroy", StringComparison.OrdinalIgnoreCase))
        {
            _manager.DestroyWindow(_state);
            return string.Empty;
        }

        if (name.Equals("Submit", StringComparison.OrdinalIgnoreCase))
            return _manager.Submit(_state, arguments);

        if (name.Equals("OnEvent", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 2)
                throw new AhkException("Gui.OnEvent requires an event name and a callback.");
            _manager.RegisterWindowEvent(
                _state,
                AhkValueOps.ToStringValue(arguments[0]),
                arguments[1],
                arguments.Length >= 3 ? arguments[2] : null);
            return string.Empty;
        }

        if (name.Equals("OnCommand", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("OnNotify", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 2)
                throw new AhkException($"Gui.{name} requires an event code and a callback.");
            _manager.RegisterWindowCommand(
                _state,
                AhkValueOps.ToStringValue(arguments[0]),
                arguments[1],
                arguments.Length >= 3 ? arguments[2] : null);
            return string.Empty;
        }

        throw new AhkException($"Window method '{name}' is not supported.");
    }

    public object? GetIndex(object? key)
    {
        string name = AhkValueOps.ToStringValue(key);
        return _manager.GetControl(_state, name);
    }

    public void SetIndex(object? key, object? value) =>
        throw new AhkException("Window indexes cannot be assigned.");

    static string? GetOptionalString(object?[] arguments, int index)
    {
        if (index >= arguments.Length || arguments[index] is null)
            return null;
        return AhkValueOps.ToStringValue(arguments[index]);
    }
}

internal sealed class ScriptGuiControlObject : IAhkDynamicObject
{
    readonly ScriptGuiManager _manager;
    readonly ScriptGuiControlState _state;

    public ScriptGuiControlObject(ScriptGuiManager manager, ScriptGuiControlState state)
    {
        _manager = manager;
        _state = state;
    }

    internal ScriptGuiControlState State => _state;

    public object? GetMember(string name)
    {
        if (name.Equals("Text", StringComparison.OrdinalIgnoreCase))
            return _manager.GetControlText(_state);
        if (name.Equals("Value", StringComparison.OrdinalIgnoreCase))
            return _manager.GetControlValue(_state);
        if (name.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
            return _manager.GetControlEnabled(_state);
        if (name.Equals("Visible", StringComparison.OrdinalIgnoreCase))
            return _manager.GetControlVisible(_state);
        if (name.Equals("Name", StringComparison.OrdinalIgnoreCase))
            return _manager.GetControlName(_state);
        if (name.Equals("Type", StringComparison.OrdinalIgnoreCase))
            return _manager.GetControlType(_state);
        throw new AhkException($"Control has no property '{name}'.");
    }

    public void SetMember(string name, object? value)
    {
        if (name.Equals("Text", StringComparison.OrdinalIgnoreCase))
        {
            _manager.SetControlText(_state, value);
            return;
        }
        if (name.Equals("Value", StringComparison.OrdinalIgnoreCase))
        {
            _manager.SetControlValue(_state, value);
            return;
        }
        if (name.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
        {
            _manager.SetControlEnabled(_state, AhkValueOps.IsTruthy(value));
            return;
        }
        if (name.Equals("Visible", StringComparison.OrdinalIgnoreCase))
        {
            _manager.SetControlVisible(_state, AhkValueOps.IsTruthy(value));
            return;
        }
        throw new AhkException($"Control has no settable property '{name}'.");
    }

    public object? InvokeMember(string name, object?[] arguments)
    {
        if (name.Equals("OnEvent", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 2)
                throw new AhkException("Control.OnEvent requires an event name and a callback.");
            _manager.RegisterControlEvent(
                _state,
                AhkValueOps.ToStringValue(arguments[0]),
                arguments[1],
                arguments.Length >= 3 ? arguments[2] : null);
            return string.Empty;
        }

        if (_state.Model.Type.Equals(ScriptUiControlTypes.ListView, StringComparison.OrdinalIgnoreCase))
            return InvokeListView(name, arguments);

        if (_state.Model.Type.Equals(ScriptUiControlTypes.TreeView, StringComparison.OrdinalIgnoreCase))
            return InvokeTreeView(name, arguments);

        if (name.Equals("Add", StringComparison.OrdinalIgnoreCase))
        {
            _manager.AddControlItems(_state, arguments);
            return this;
        }

        if (name.Equals("Delete", StringComparison.OrdinalIgnoreCase))
        {
            _manager.DeleteControlItems(_state, arguments);
            return this;
        }

        if (name.Equals("Choose", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Control.Choose requires an item index.");
            _manager.ChooseControlIndex(_state, arguments[0]);
            return this;
        }

        throw new AhkException($"Control method '{name}' is not supported.");
    }

    object? InvokeListView(string name, object?[] arguments)
    {
        if (name.Equals("Add", StringComparison.OrdinalIgnoreCase))
            return _manager.AddListViewRow(_state, arguments);
        if (name.Equals("Insert", StringComparison.OrdinalIgnoreCase))
            return _manager.InsertListViewRow(_state, arguments);
        if (name.Equals("Modify", StringComparison.OrdinalIgnoreCase))
            return _manager.ModifyListViewRow(_state, arguments);
        if (name.Equals("Delete", StringComparison.OrdinalIgnoreCase))
            return _manager.DeleteListViewRow(_state, arguments);
        if (name.Equals("GetCount", StringComparison.OrdinalIgnoreCase))
            return _manager.GetListViewRowCount(_state);
        if (name.Equals("GetText", StringComparison.OrdinalIgnoreCase))
            return _manager.GetListViewText(_state, arguments);
        if (name.Equals("GetNext", StringComparison.OrdinalIgnoreCase))
            return _manager.GetListViewNext(_state, arguments);
        if (name.Equals("InsertCol", StringComparison.OrdinalIgnoreCase))
            return _manager.InsertListViewColumn(_state, arguments);
        if (name.Equals("ModifyCol", StringComparison.OrdinalIgnoreCase))
            return _manager.ModifyListViewColumn(_state, arguments);
        throw new AhkException($"ListView method '{name}' is not supported.");
    }

    object? InvokeTreeView(string name, object?[] arguments)
    {
        if (name.Equals("Add", StringComparison.OrdinalIgnoreCase))
            return _manager.AddTreeNode(_state, arguments);
        if (name.Equals("Modify", StringComparison.OrdinalIgnoreCase))
            return _manager.ModifyTreeNode(_state, arguments);
        if (name.Equals("Delete", StringComparison.OrdinalIgnoreCase))
            return _manager.DeleteTreeNode(_state, arguments);
        if (name.Equals("GetText", StringComparison.OrdinalIgnoreCase))
            return _manager.GetTreeNodeText(_state, arguments);
        if (name.Equals("GetSelection", StringComparison.OrdinalIgnoreCase))
            return _manager.GetTreeSelection(_state);
        if (name.Equals("GetChild", StringComparison.OrdinalIgnoreCase))
            return _manager.GetTreeChild(_state, arguments);
        if (name.Equals("GetParent", StringComparison.OrdinalIgnoreCase))
            return _manager.GetTreeParent(_state, arguments);
        throw new AhkException($"TreeView method '{name}' is not supported.");
    }

    public object? GetIndex(object? key) =>
        throw new AhkException("Control indexes are not supported.");

    public void SetIndex(object? key, object? value) =>
        throw new AhkException("Control indexes are not supported.");
}

internal sealed class ScriptGuiMenuObject : IAhkDynamicObject
{
    readonly ScriptGuiManager _manager;
    readonly ScriptGuiMenuState _state;

    public ScriptGuiMenuObject(ScriptGuiManager manager, ScriptGuiMenuState state)
    {
        _manager = manager;
        _state = state;
    }

    internal ScriptGuiMenuState State => _state;

    public object? GetMember(string name) =>
        throw new AhkException($"Menu has no property '{name}'.");

    public void SetMember(string name, object? value) =>
        throw new AhkException($"Menu has no property '{name}'.");

    public object? InvokeMember(string name, object?[] arguments)
    {
        if (name.Equals("Add", StringComparison.OrdinalIgnoreCase))
        {
            _manager.AddMenuItem(_state, arguments);
            return this;
        }

        if (name.Equals("Remove", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Menu.Remove requires an item name.");
            _manager.RemoveMenuItem(_state, AhkValueOps.ToStringValue(arguments[0]));
            return this;
        }

        if (name.Equals("Delete", StringComparison.OrdinalIgnoreCase))
        {
            _manager.DeleteMenu(_state);
            return string.Empty;
        }

        if (name.Equals("Check", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Menu.Check requires an item name.");
            _manager.SetMenuItemChecked(_state, AhkValueOps.ToStringValue(arguments[0]), true);
            return this;
        }

        if (name.Equals("Uncheck", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Menu.Uncheck requires an item name.");
            _manager.SetMenuItemChecked(_state, AhkValueOps.ToStringValue(arguments[0]), false);
            return this;
        }

        if (name.Equals("Enable", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Menu.Enable requires an item name.");
            _manager.SetMenuItemEnabled(_state, AhkValueOps.ToStringValue(arguments[0]), true);
            return this;
        }

        if (name.Equals("Disable", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Length < 1)
                throw new AhkException("Menu.Disable requires an item name.");
            _manager.SetMenuItemEnabled(_state, AhkValueOps.ToStringValue(arguments[0]), false);
            return this;
        }

        if (name.Equals("Show", StringComparison.OrdinalIgnoreCase))
        {
            int x = arguments.Length >= 1 && arguments[0] is not null ? (int)AhkValueOps.ToInteger(arguments[0]) : 0;
            int y = arguments.Length >= 2 && arguments[1] is not null ? (int)AhkValueOps.ToInteger(arguments[1]) : 0;
            _manager.ShowMenu(_state, x, y);
            return string.Empty;
        }

        if (name.Equals("Hide", StringComparison.OrdinalIgnoreCase))
        {
            _manager.HideMenu(_state);
            return string.Empty;
        }

        throw new AhkException($"Menu method '{name}' is not supported.");
    }

    public object? GetIndex(object? key) =>
        throw new AhkException("Menu indexes are not supported.");

    public void SetIndex(object? key, object? value) =>
        throw new AhkException("Menu indexes are not supported.");
}
