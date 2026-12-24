using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.UI;
using KeyDeck.Core.Features;

namespace KeyDeck.UI.Settings;

/// <summary>AwAUI settings window hosting the function-group switches.</summary>
public sealed class SettingsWindow
{
    readonly Window _window;

    public SettingsWindow(
        FeatureRegistry registry,
        Bitmap? icon = null,
        Action? openCLaunchImport = null,
        Action? openScriptManager = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _window = new Window(new WindowOptions
        {
            Title = "设置",
            Size = new Size(520, 520),
            MinWidth = 420,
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
            Content = new SettingsView(registry, openCLaunchImport, openScriptManager),
        };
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
