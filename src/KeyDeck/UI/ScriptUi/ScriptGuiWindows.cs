using AHK;
using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;

namespace KeyDeck.UI.ScriptUi;

/// <summary>UI-thread presenter for script Gui windows and menus; abstracted for host unit tests.</summary>
public interface IScriptGuiPresenter
{
    void ShowWindow(ScriptUiWindowModel window, Action<ScriptUiEvent> postEvent);

    void UpdateWindow(ScriptUiWindowModel window);

    void HideWindow(string windowId);

    void CloseWindow(string windowId);

    void ShowMenu(ScriptUiMenuModel menu, int x, int y, Action<ScriptUiEvent> postEvent);

    void CloseMenu(string menuId);
}

/// <summary>
/// AwAUI implementation of script Gui windows and menu popups. All members must be called on
/// the AwAUI UI thread; <see cref="AwAuiScriptUiHost"/> marshals script-thread calls.
/// </summary>
public sealed class ScriptGuiWindows : IScriptGuiPresenter, IDisposable
{
    readonly Dictionary<string, ScriptGuiWindow> _windows = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Window> _menus = new(StringComparer.OrdinalIgnoreCase);
    readonly ScriptUiControlFactoryRegistry _controlFactories = new();
    readonly AwAUI.Graphics.Bitmap? _icon;

    public ScriptGuiWindows(AwAUI.Graphics.Bitmap? icon = null)
    {
        _icon = icon;
    }

    /// <summary>Registry of host-side factories for custom (non-builtin) control types.</summary>
    public ScriptUiControlFactoryRegistry ControlFactories => _controlFactories;

    public void ShowWindow(ScriptUiWindowModel model, Action<ScriptUiEvent> postEvent)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(postEvent);

        if (_windows.TryGetValue(model.Id, out ScriptGuiWindow? existing))
        {
            if (!existing.Window.IsClosed)
            {
                existing.Update(model);
                existing.Window.Show();
                existing.Window.Activate();
                return;
            }
            _windows.Remove(model.Id);
        }

        var created = new ScriptGuiWindow(model, postEvent, _controlFactories, _icon);
        _windows[model.Id] = created;
        ScriptGuiWindow captured = created;
        created.Window.Closed += _ => RemoveWindow(model.Id, captured);
        created.Show();
    }

    public void UpdateWindow(ScriptUiWindowModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (_windows.TryGetValue(model.Id, out ScriptGuiWindow? window))
            window.Update(model);
    }

    public void HideWindow(string windowId)
    {
        if (_windows.TryGetValue(windowId, out ScriptGuiWindow? window) && !window.Window.IsClosed)
            window.Window.Hide();
    }

    public void CloseWindow(string windowId)
    {
        if (_windows.Remove(windowId, out ScriptGuiWindow? window))
            window.CloseProgrammatically();
    }

    public void ShowMenu(ScriptUiMenuModel menu, int x, int y, Action<ScriptUiEvent> postEvent)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(postEvent);
        CloseMenu(menu.Id);

        if (x == 0 && y == 0 && NativeMethods.GetCursorPos(out NativeMethods.POINT cursor))
        {
            x = cursor.X;
            y = cursor.Y;
        }

        double width = ComputeMenuWidth(menu);
        double height = ScriptMenuView.ComputeHeight(menu.Items, null);
        Window? popup = null;
        bool closing = false;

        void ClosePopup()
        {
            if (closing || popup is null)
                return;
            closing = true;
            if (_menus.TryGetValue(menu.Id, out Window? current) && ReferenceEquals(current, popup))
                _menus.Remove(menu.Id);
            CloseIfOpen(popup);
        }

        var view = new ScriptMenuView(menu, item =>
        {
            postEvent(new ScriptUiEvent
            {
                WindowId = menu.Id,
                ControlId = item.Id,
                EventName = "Click",
                Value = item.Text,
            });
            ClosePopup();
        }, newHeight =>
        {
            if (popup is null || popup.IsClosed || closing)
                return;
            popup.Resize(new Size((float)width, (float)Math.Max(36, newHeight)));
        });

        popup = new Window(new WindowOptions
        {
            Title = "KeyDeck 菜单",
            Size = new Size((float)width, (float)Math.Max(36, height)),
            Position = new Point(x, y),
            Resizable = false,
            ShowInTaskbar = false,
            ShowActivated = true,
            Topmost = true,
            Decorations = WindowDecorations.None,
            Backdrop = WindowBackdrop.Acrylic,
            BackdropCornerRadius = 8,
            CornerPreference = WindowCornerPreference.Round,
            Theme = WindowTheme.Dark,
            StartupLocation = WindowStartupLocation.Manual,
        })
        {
            Content = view,
        };

        Window created = popup;
        _menus[menu.Id] = created;
        created.Deactivated += _ =>
        {
            if (closing)
                return;
            postEvent(new ScriptUiEvent { WindowId = menu.Id, EventName = "Close" });
            ClosePopup();
        };
        created.Closed += _ =>
        {
            if (_menus.TryGetValue(menu.Id, out Window? current) && ReferenceEquals(current, created))
                _menus.Remove(menu.Id);
        };
        created.Show();
        created.Activate();
    }

    public void CloseMenu(string menuId)
    {
        if (_menus.Remove(menuId, out Window? popup))
            CloseIfOpen(popup);
    }

    public void Dispose()
    {
        foreach (ScriptGuiWindow window in _windows.Values.ToArray())
            window.CloseProgrammatically();
        _windows.Clear();

        foreach (Window menu in _menus.Values.ToArray())
            CloseIfOpen(menu);
        _menus.Clear();
    }

    void RemoveWindow(string windowId, ScriptGuiWindow window)
    {
        if (_windows.TryGetValue(windowId, out ScriptGuiWindow? current) && ReferenceEquals(current, window))
            _windows.Remove(windowId);
    }

    static void CloseIfOpen(Window window)
    {
        if (window.IsClosed)
            return;
        try
        {
            window.Close();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    static double ComputeMenuWidth(ScriptUiMenuModel menu)
    {
        int longest = MaxMenuTextLength(menu, 0);
        return Math.Clamp(52 + Math.Min(longest, 48) * 7.2, 140, 420);
    }

    static int MaxMenuTextLength(ScriptUiMenuModel menu, int depth)
    {
        int longest = 0;
        foreach (ScriptUiMenuItemModel item in menu.Items)
        {
            if (item.IsSeparator)
                continue;
            int length = item.Text.Replace("&", string.Empty, StringComparison.Ordinal).Length + depth * 2 + 3;
            longest = Math.Max(longest, length);
            if (item.Submenu is not null)
                longest = Math.Max(longest, MaxMenuTextLength(item.Submenu, depth + 1));
        }
        return longest;
    }
}

internal sealed class ScriptGuiWindow
{
    readonly ScriptGuiView _view;
    double _width;
    double _height;
    bool _allowClose;

    public ScriptGuiWindow(
        ScriptUiWindowModel model,
        Action<ScriptUiEvent> postEvent,
        ScriptUiControlFactoryRegistry factories,
        AwAUI.Graphics.Bitmap? icon = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(postEvent);
        ArgumentNullException.ThrowIfNull(factories);

        _view = new ScriptGuiView(model, postEvent, factories);
        _width = model.Width;
        _height = model.Height;
        string windowId = model.Id;
        Window = new Window(CreateOptions(model, icon))
        {
            Content = _view,
        };
        Window.Opened += _ => _view.FocusRoot();
        Window.ClosingRequested += args =>
        {
            if (args.IsProgrammatic || _allowClose)
                return;
            args.Cancel = true;
            postEvent(new ScriptUiEvent { WindowId = windowId, EventName = "Close" });
        };
    }

    public Window Window { get; }

    public void Show()
    {
        Window.Show();
        Window.Activate();
        _view.FocusRoot();
    }

    public void Update(ScriptUiWindowModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _view.UpdateModel(model);
        if (Window.IsClosed)
            return;
        if (!string.Equals(Window.Title, model.Title, StringComparison.Ordinal))
            Window.Title = model.Title;
        if (model.Width > 0 && model.Height > 0 &&
            (Math.Abs(model.Width - _width) > 0.01 || Math.Abs(model.Height - _height) > 0.01))
        {
            _width = model.Width;
            _height = model.Height;
            Window.Resize(new Size((float)model.Width, (float)model.Height));
        }
    }

    public void CloseProgrammatically()
    {
        _allowClose = true;
        if (Window.IsClosed)
            return;
        try
        {
            Window.Close();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    static WindowOptions CreateOptions(ScriptUiWindowModel model, AwAUI.Graphics.Bitmap? icon)
    {
        var options = new WindowOptions
        {
            Title = string.IsNullOrEmpty(model.Title) ? "KeyDeck" : model.Title,
            Size = new Size((float)model.Width, (float)model.Height),
            Resizable = model.Resizable,
            ShowInTaskbar = true,
            Topmost = model.AlwaysOnTop,
            Theme = WindowTheme.Dark,
            StartupLocation = WindowStartupLocation.CenterScreen,
            Icon = icon,
        };

        if (model.X is int x && model.Y is int y)
        {
            options.StartupLocation = WindowStartupLocation.Manual;
            options.Position = new Point(x, y);
        }

        return options;
    }
}
