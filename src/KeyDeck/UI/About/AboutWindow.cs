using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.UI;

namespace KeyDeck.UI.About;

/// <summary>Standalone AwAUI window hosting <see cref="AboutView"/>.</summary>
public sealed class AboutWindow
{
    readonly Window _window;

    public AboutWindow(Bitmap? icon = null)
    {
        Window? window = null;
        window = new Window(new WindowOptions
        {
            Title = "关于 KeyDeck",
            Size = new Size(460, 310),
            Resizable = false,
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
            Content = new AboutView(() => window?.Close()),
        };
        _window = window;
    }

    public bool IsClosed => _window.IsClosed;

    public void Show()
    {
        if (_window.IsClosed)
            return;
        _window.Show();
        _window.Activate();
    }

    public void Close()
    {
        if (!_window.IsClosed)
            _window.Close();
    }
}
