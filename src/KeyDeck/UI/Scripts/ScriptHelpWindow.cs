using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.UI;
using KeyDeck.Core.Scripts;

namespace KeyDeck.UI.Scripts;

/// <summary>Standalone AwAUI window hosting <see cref="ScriptHelpView"/>.</summary>
public sealed class ScriptHelpWindow
{
    readonly Window _window;

    public ScriptHelpWindow(Bitmap? icon = null)
    {
        _window = new Window(new WindowOptions
        {
            Title = ScriptReference.DocumentTitle,
            Size = new Size(720, 640),
            MinWidth = 520,
            MinHeight = 420,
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
            Content = new ScriptHelpView(),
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

    public void Close()
    {
        if (!_window.IsClosed)
            _window.Close();
    }
}
