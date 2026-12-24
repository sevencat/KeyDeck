using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Ai;

namespace KeyDeck.UI.Ai;

/// <summary>Standalone AwAUI window hosting the built-in AI chat view.</summary>
public sealed class AiChatWindow
{
    readonly Window _window;
    readonly AiChatView _view;

    public AiChatWindow(AiChatManager manager, Bitmap? icon = null, IDispatcher? dispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(manager);
        _view = new AiChatView(manager, dispatcher);
        _window = new Window(new WindowOptions
        {
            Title = "AI 问答",
            Size = new Size(880, 560),
            MinWidth = 680,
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
            Content = _view,
        };
        _window.Closed += _ => _view.HandleWindowClosed();
    }

    public bool IsClosed => _window.IsClosed;

    public AiChatView View => _view;

    public void Show()
    {
        if (_window.IsClosed) return;
        _window.Show();
        _window.Activate();
    }

    public void Activate()
    {
        if (!_window.IsClosed)
            _window.Activate();
    }

    public void CancelGeneration() => _view.CancelGeneration();

    public void Close()
    {
        _view.CancelGeneration();
        if (!_window.IsClosed)
            _window.Close();
    }
}
