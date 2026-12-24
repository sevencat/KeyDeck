using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Core.Apps;
using KeyDeck.Core.Configuration;
using KeyDeck.Core.Features;
using KeyDeck.Scripts;
using KeyDeck.Storage;
using KeyDeck.UI;
using KeyDeck.UI.ScriptUi;
using KeyDeck.UI.Settings;

namespace KeyDeck;

public sealed class KeyDeckApp : Application
{
    const double WindowWidth = 820;
    const double WindowHeight = 460;

    static KeyDeckApp? s_instance;

    readonly KeyDeckDatabase _database = new();
    readonly ConfigStore _store;
    readonly DebouncedConfigSaver _configSaver;
    AppConfig _config = new();
    Window? _window;
    MainView? _view;
    FeatureRegistry? _features;
    SettingsWindow? _settingsWindow;
    AwAuiScriptUiHost? _scriptUi;
    KeyDeckScriptRuntime? _scriptRuntime;
    ScriptCatalog? _scriptCatalog;
    TrayIcon? _tray;
    GlobalHotKeyRegistration? _hotkey;
    IDispatcher? _dispatcher;
    Bitmap? _appIcon;
    bool _pinned;

    public static void HandleExternalActivation() => s_instance?.ShowFromExternalActivation();

    public KeyDeckApp()
    {
        _store = new ConfigStore(_database);
        _configSaver = new DebouncedConfigSaver(_store);
    }

    public override void Initialize()
    {
        _config = _store.Load();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (Lifetime is not DesktopApplicationLifetime desktop) return;

        s_instance = this;
        _dispatcher = Lifetime.PlatformBackend?.Dispatcher;
        _appIcon = LoadAppIcon();
        _features = KeyDeckFeatures.CreateRegistry(_database.FeatureGroups, OpenSettings);

        _scriptUi = new AwAuiScriptUiHost(_dispatcher, () => _window);
        _scriptRuntime = new KeyDeckScriptRuntime(_database, _scriptUi);
        _scriptCatalog = new ScriptCatalog(_database, _features, _scriptRuntime);
        _scriptCatalog.Refresh();

        _view = new MainView(_config, _features, _dispatcher, _scriptCatalog) { HideRequested = HideWindow, PinnedChanged = OnPinnedChanged };
        _view.SaveRequested = config => _configSaver.Schedule(config);
        _window = new Window(CreateWindowOptions())
        {
            Content = _view,
        };
        _window.Opened += _ => _view?.FocusSearch();
        _window.Activated += _ => _view?.FocusSearch();
        _window.Deactivated += _ =>
        {
            if (!_pinned) HideWindow();
        };
        _window.ClosingRequested += e =>
        {
            if (e.IsProgrammatic) return;
            e.Cancel = true;
            HideWindow();
        };

        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        SetupHotKey();
        SetupTray();

        _ = LoadAppsAsync();
    }

    async Task LoadAppsAsync()
    {
        IReadOnlyList<AppEntry> entries;
        try
        {
            entries = await Task.Run(() => StartMenuScanner.ScanStartMenu()).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            entries = [];
        }

        void Apply()
        {
            if (_view is not null)
                _view.SetApps(entries);
        }

        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Post(Apply);
        else
            Apply();
    }

    public override void OnExit(int exitCode)
    {
        s_instance = null;
        _settingsWindow?.Close();
        _settingsWindow = null;
        _features = null;
        _scriptCatalog = null;
        _scriptUi?.Dispose();
        _scriptUi = null;
        _scriptRuntime = null;
        _configSaver.Dispose();
        _database.Dispose();
        DisconnectShell();
        _appIcon?.Dispose();
        _appIcon = null;
        base.OnExit(exitCode);
    }

    static Bitmap? LoadAppIcon()
    {
        try
        {
            using Stream? stream = typeof(KeyDeckApp).Assembly.GetManifestResourceStream("KeyDeck.Assets.keydeck-256.png");
            if (stream is null) return null;
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return ImageDecoder.Decode(buffer.ToArray());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    public void ShowFromExternalActivation()
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Post(ShowWindow);
        else
            ShowWindow();
    }

    void OnPinnedChanged(bool pinned)
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Post(() => _pinned = pinned);
        else
            _pinned = pinned;
    }

    WindowOptions CreateWindowOptions()
    {
        var options = new WindowOptions
        {
            Title = "KeyDeck",
            Size = new Size((float)WindowWidth, (float)WindowHeight),
            Resizable = false,
            ShowInTaskbar = false,
            Topmost = true,
            Decorations = WindowDecorations.None,
            Backdrop = WindowBackdrop.Acrylic,
            BackdropCornerRadius = 12,
            CornerPreference = WindowCornerPreference.Round,
            Theme = WindowTheme.Dark,
            StartupLocation = WindowStartupLocation.Manual,
            Icon = _appIcon,
        };

        if (FindCursorScreen() is { } screen)
        {
            var area = screen.WorkingArea;
            options.Position = new Point(
                area.X + Math.Max(0f, (area.Width - (float)WindowWidth) / 2f),
                area.Y + Math.Max(0f, (area.Height - (float)WindowHeight) / 2f));
        }

        return options;
    }

    Screen? FindCursorScreen()
    {
        var screens = Platform.Screens;
        if (!screens.IsSupported) return null;

        if (!NativeMethods.GetCursorPos(out NativeMethods.POINT cursor))
            return screens.Primary;

        foreach (var screen in screens.All)
        {
            var bounds = screen.Bounds;
            double scale = screen.Scaling > 0 ? screen.Scaling : 1d;
            double left = bounds.X * scale;
            double top = bounds.Y * scale;
            double right = bounds.Right * scale;
            double bottom = bounds.Bottom * scale;
            if (cursor.X >= left && cursor.X < right && cursor.Y >= top && cursor.Y < bottom)
                return screen;
        }

        return screens.Primary;
    }

    void ToggleWindow()
    {
        if (_window is null || _window.IsClosed) return;

        if (_window.IsVisible)
            HideWindow();
        else
            ShowWindow();
    }

    void ShowWindow()
    {
        if (_window is null || _window.IsClosed) return;

        if (!_window.IsVisible)
        {
            if (FindCursorScreen() is { } screen)
                _window.CenterOnScreen(screen);
            _window.Show();
        }

        _window.Activate();
        _view?.FocusSearch();
    }

    void HideWindow()
    {
        if (_window is { IsVisible: true })
            _window.Hide();
    }

    void ReloadConfig()
    {
        _configSaver.Flush();
        _config = _store.Load();
        _view?.ApplyConfig(_config);
    }

    void OpenSettings()
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.Post(OpenSettings);
            return;
        }

        if (_features is null) return;
        if (_settingsWindow is null || _settingsWindow.IsClosed)
            _settingsWindow = new SettingsWindow(_features, _appIcon);
        _settingsWindow.Show();
    }

    void ExitApp()
    {
        DisconnectShell();
        Lifetime?.Shutdown(0);
    }

    void DisconnectShell()
    {
        _hotkey?.Dispose();
        _hotkey = null;
        _tray?.Dispose();
        _tray = null;
    }

    void SetupHotKey()
    {
        var hotKeys = Platform.HotKeys;
        if (!hotKeys.IsSupported) return;

        GlobalHotKeyGesture[] candidates =
        [
            new GlobalHotKeyGesture(PhysicalKey.Space, KeyModifiers.Alt),
            new GlobalHotKeyGesture(PhysicalKey.Space, KeyModifiers.Control | KeyModifiers.Alt),
        ];

        for (int i = 0; i < candidates.Length; i++)
        {
            _hotkey = hotKeys.Register(candidates[i], ToggleWindow);
            if (_hotkey is not null)
            {
                _view?.SetHotKeyLabel(i == 0 ? "Alt+Space" : "Ctrl+Alt+Space");
                break;
            }
        }
    }

    void SetupTray()
    {
        var trayService = Platform.Tray;
        if (!trayService.IsSupported) return;

        _tray = trayService.Create();
        if (_appIcon is not null)
            _tray.Icon = _appIcon;
        _tray.ToolTip = _hotkey is { } hotkey ? $"KeyDeck ({hotkey.Gesture})" : "KeyDeck";

        var menu = new NativeMenu();
        menu.Items.Add(new NativeMenuItem("显示 / 隐藏", ToggleWindow));
        menu.Items.Add(new NativeMenuItem("设置…", OpenSettings));
        menu.Items.Add(new NativeMenuItem("重新加载配置", ReloadConfig));
        menu.Items.Add(NativeMenuItem.Separator());
        menu.Items.Add(new NativeMenuItem("退出", ExitApp));
        _tray.Menu = menu;
        _tray.Clicked += ToggleWindow;
        _tray.IsVisible = true;
    }
}
