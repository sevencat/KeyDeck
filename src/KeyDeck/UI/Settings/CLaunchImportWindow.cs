using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Core.Configuration;

namespace KeyDeck.UI.Settings;

/// <summary>Standalone AwAUI window that lets the user pick a CLaunch.ini and overwrite the current panel.</summary>
public sealed class CLaunchImportWindow
{
    readonly Window _window;
    readonly CLaunchImportView _view;

    public CLaunchImportWindow(
        Func<string, CLaunchImportResult> import,
        string? defaultPath = null,
        Bitmap? icon = null,
        IDispatcher? dispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(import);
        _view = new CLaunchImportView(import, defaultPath, dispatcher, Close);
        _window = new Window(new WindowOptions
        {
            Title = "导入 CLaunch 配置",
            Size = new Size(560, 420),
            MinWidth = 460,
            MinHeight = 360,
            Resizable = true,
            ShowInTaskbar = true,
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
        if (_window.IsClosed)
            return;
        _window.Show();
        _window.Activate();
    }

    public void Activate()
    {
        if (!_window.IsClosed)
            _window.Activate();
    }

    public void Close()
    {
        if (!_window.IsClosed)
            _window.Close();
    }
}
