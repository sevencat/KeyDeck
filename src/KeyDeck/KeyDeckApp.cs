using System.Diagnostics;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Ai;
using KeyDeck.Core.Apps;
using KeyDeck.Core.Configuration;
using KeyDeck.Core.Features;
using KeyDeck.Scripts;
using KeyDeck.Storage;
using KeyDeck.Storage.Records;
using KeyDeck.UI;
using KeyDeck.UI.About;
using KeyDeck.UI.Ai;
using KeyDeck.UI.ScriptUi;
using KeyDeck.UI.Scripts;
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
    AboutWindow? _aboutWindow;
    CLaunchImportWindow? _cLaunchImportWindow;
    ScriptManagerWindow? _scriptManagerWindow;
    AiSettingsService? _aiSettings;
    OpenAiChatClient? _aiClient;
    AiChatManager? _aiChatManager;
    AiChatWindow? _aiChatWindow;
    AwAuiScriptUiHost? _scriptUi;
    KeyDeckScriptRuntime? _scriptRuntime;
    ScriptCatalog? _scriptCatalog;
    ScriptManager? _scriptManager;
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
        _features = KeyDeckFeatures.CreateRegistry(_database.FeatureGroups, OpenSettings, OpenAiChat);
        _aiSettings = new AiSettingsService(_database.AppSettings, _database.Secrets);
        _aiClient = new OpenAiChatClient();
        _aiChatManager = new AiChatManager(_features, _database.Ai, _aiSettings, _aiClient);
        _aiChatManager.GroupDisabled += OnAiGroupDisabled;

        _scriptUi = new AwAuiScriptUiHost(_dispatcher, () => _window, _appIcon);
        _scriptRuntime = new KeyDeckScriptRuntime(_database, _scriptUi);
        _scriptCatalog = new ScriptCatalog(_database, _features, _scriptRuntime);
        _scriptCatalog.Refresh();
        _scriptManager = new ScriptManager(_scriptCatalog, _scriptRuntime);

        _view = new MainView(_config, _features, _dispatcher, _scriptCatalog, _appIcon)
        {
            HideRequested = HideWindow,
            PinnedChanged = OnPinnedChanged,
            OpenSettingsRequested = OpenSettingsFromLauncher,
            OpenScriptManagerRequested = OpenScriptManagerFromLauncher,
            OpenAboutRequested = OpenAboutFromLauncher,
        };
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
        _aiChatWindow?.CancelGeneration();
        _aiChatWindow?.Close();
        _aiChatWindow = null;
        if (_aiChatManager is not null)
        {
            _aiChatManager.GroupDisabled -= OnAiGroupDisabled;
            _aiChatManager.Dispose();
            _aiChatManager = null;
        }
        _aiClient?.Dispose();
        _aiClient = null;
        _aiSettings = null;
        _settingsWindow?.Close();
        _settingsWindow = null;
        _aboutWindow?.Close();
        _aboutWindow = null;
        _cLaunchImportWindow?.Close();
        _cLaunchImportWindow = null;
        _scriptManagerWindow?.Close();
        _scriptManagerWindow = null;
        _features = null;
        _scriptManager = null;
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

    void OpenSettingsFromLauncher()
    {
        HideWindow();
        OpenSettings();
    }

    void OpenScriptManagerFromLauncher()
    {
        HideWindow();
        OpenScriptManager();
    }

    void OpenAboutFromLauncher()
    {
        HideWindow();
        OpenAbout();
    }

    void OpenAbout()
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.Post(OpenAbout);
            return;
        }

        if (_aboutWindow is null || _aboutWindow.IsClosed)
            _aboutWindow = new AboutWindow(_appIcon);
        _aboutWindow.Show();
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
            _settingsWindow = new SettingsWindow(_features, _appIcon, OpenCLaunchImport, OpenScriptManager);
        _settingsWindow.Show();
    }

    void OpenScriptManager()
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.Post(OpenScriptManager);
            return;
        }

        if (_scriptManager is null) return;
        if (_scriptManagerWindow is null || _scriptManagerWindow.IsClosed)
        {
            _scriptManagerWindow = new ScriptManagerWindow(
                _scriptManager.ListScripts,
                _scriptManager.Save,
                _scriptManager.Delete,
                _scriptManager.Refresh,
                OpenScriptsFolder,
                _scriptManager.ScriptsDirectory,
                _appIcon,
                _scriptManager.ExecuteAsync,
                _scriptManager.Rename,
                _dispatcher);
        }
        _scriptManagerWindow.Show();
    }

    string? OpenScriptsFolder()
    {
        if (_scriptManager is null)
            return "脚本目录不可用。";
        try
        {
            string directory = _scriptManager.ScriptsDirectory;
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo { FileName = directory, UseShellExecute = true });
            return null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return $"无法打开脚本文件夹：{ex.Message}";
        }
    }

    void OpenCLaunchImport()
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.Post(OpenCLaunchImport);
            return;
        }

        if (_cLaunchImportWindow is null || _cLaunchImportWindow.IsClosed)
        {
            _cLaunchImportWindow = new CLaunchImportWindow(
                ImportCLaunchIni,
                CLaunchIniImporter.FindDefaultIniPath(),
                _appIcon,
                _dispatcher);
        }
        _cLaunchImportWindow.Show();
    }

    internal CLaunchImportResult ImportCLaunchIni(string path)
    {
        CLaunchImportResult result = CLaunchIniImporter.ImportFile(path);
        if (result.TabCount == 0)
            throw new InvalidDataException("未在所选文件中找到 CLaunch 页面（[Page000] 等）。");
        if (result.ItemCount == 0)
            throw new InvalidDataException($"没有可导入的快捷项（已跳过 {result.Skipped.Count} 项）。");

        _configSaver.Flush();
        _config.Panel = result.Panel;
        _config.Normalize();
        _store.Save(_config);
        _view?.ApplyConfig(_config);
        return result;
    }

    void OpenAiChat()
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.Post(OpenAiChat);
            return;
        }

        if (_features is null || _aiChatManager is null) return;
        if (!_features.IsGroupEnabled(KeyDeckFeatures.AiGroupId)) return;
        if (_aiChatWindow is null || _aiChatWindow.IsClosed)
            _aiChatWindow = new AiChatWindow(_aiChatManager, _appIcon, _dispatcher);
        _aiChatWindow.Show();
    }

    void OnAiGroupDisabled()
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.Post(CloseAiChat);
            return;
        }
        CloseAiChat();
    }

    void CloseAiChat()
    {
        if (_aiChatWindow is null) return;
        _aiChatWindow.CancelGeneration();
        _aiChatWindow.Close();
        _aiChatWindow = null;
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
