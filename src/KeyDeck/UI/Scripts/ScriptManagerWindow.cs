using AHK;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Storage.Records;

namespace KeyDeck.UI.Scripts;

/// <summary>Standalone AwAUI window hosting <see cref="ScriptManagerView"/>.</summary>
public sealed class ScriptManagerWindow
{
    readonly Window _window;
    readonly ScriptManagerView _view;
    readonly Bitmap? _icon;
    ScriptHelpWindow? _helpWindow;

    public ScriptManagerWindow(
        Func<IReadOnlyList<ScriptRecord>> list,
        Func<string?, string, string, ScriptRecord> save,
        Func<string, bool> delete,
        Func<IReadOnlyList<ScriptRecord>> reload,
        Func<string?>? openFolder,
        string scriptsDirectory,
        Bitmap? icon = null,
        Func<string, IReadOnlyList<string>, CancellationToken, Task<ScriptResult>>? execute = null,
        Func<string, string, ScriptRecord>? rename = null,
        IDispatcher? dispatcher = null)
    {
        _icon = icon;
        _view = new ScriptManagerView(
            list,
            save,
            delete,
            reload,
            openFolder,
            scriptsDirectory,
            execute,
            rename,
            dispatcher,
            OpenHelp);
        _window = new Window(new WindowOptions
        {
            Title = "脚本管理",
            Size = new Size(820, 620),
            MinWidth = 640,
            MinHeight = 480,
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
        _window.Closed += _ =>
        {
            _view.HandleWindowClosed();
            _helpWindow?.Close();
            _helpWindow = null;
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
        _helpWindow?.Close();
        _helpWindow = null;
        if (!_window.IsClosed)
            _window.Close();
    }

    void OpenHelp()
    {
        if (_window.IsClosed)
            return;
        if (_helpWindow is null || _helpWindow.IsClosed)
            _helpWindow = new ScriptHelpWindow(_icon);
        _helpWindow.Show();
    }
}
