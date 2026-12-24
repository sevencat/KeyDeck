using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Core.Configuration;

namespace KeyDeck.UI;

/// <summary>Standalone AwAUI window hosting <see cref="CellPropertiesView"/> ("项目属性").</summary>
public sealed class CellPropertiesWindow
{
    readonly Window _window;
    readonly CellPropertiesView _view;

    public CellPropertiesWindow(
        ShortcutItem item,
        PanelTarget? target,
        string? resolvedName,
        string? unavailableReason,
        Func<string?, ImageSource?> iconLookup,
        Action<ShortcutItem> apply,
        Bitmap? icon = null,
        IDispatcher? dispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        _view = new CellPropertiesView(
            item,
            target,
            resolvedName,
            unavailableReason,
            iconLookup,
            apply,
            dispatcher,
            Close);
        bool isApp = item.Kind == PanelItemKind.App;
        _window = new Window(new WindowOptions
        {
            Title = "项目属性",
            Size = new Size(540, isApp ? 470 : 260),
            MinWidth = 440,
            MinHeight = 240,
            Resizable = false,
            ShowInTaskbar = false,
            Topmost = true,
            Decorations = WindowDecorations.System,
            Backdrop = WindowBackdrop.Acrylic,
            CornerPreference = WindowCornerPreference.Round,
            Theme = WindowTheme.Dark,
            StartupLocation = WindowStartupLocation.CenterScreen,
            Icon = icon,
        })
        {
            Content = _view,
        };
        _window.Closed += _ => _view.HandleWindowClosed();
    }

    public bool IsClosed => _window.IsClosed;

    public void Show()
    {
        if (_window.IsClosed) return;
        _window.Show();
        _window.Activate();
    }

    public void Close()
    {
        if (!_window.IsClosed)
            _window.Close();
    }
}
