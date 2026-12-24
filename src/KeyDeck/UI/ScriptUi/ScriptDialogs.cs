using AHK;
using AwAUI;
using AwAUI.Controls;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;

namespace KeyDeck.UI.ScriptUi;

/// <summary>UI-thread presenter used by <see cref="AwAuiScriptUiHost"/>; abstracted so host plumbing can be unit tested.</summary>
public interface IScriptDialogPresenter
{
    Task<string> ShowMessageBoxAsync(ScriptMessageBoxRequest request, CancellationToken cancellationToken = default);

    Task<string?> ShowInputBoxAsync(ScriptInputBoxRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ShowFileSelectAsync(ScriptFileSelectRequest request, CancellationToken cancellationToken = default);

    Task<string?> ShowFolderSelectAsync(ScriptFolderSelectRequest request, CancellationToken cancellationToken = default);

    void ShowToolTip(ScriptToolTipRequest request);
}

/// <summary>
/// AwAUI implementation of script dialogs: modal message/input windows built from AwAUI
/// components, file/folder pickers through <see cref="StorageProvider"/> and borderless tool
/// tip windows. All members must run on the AwAUI UI thread.
/// </summary>
public sealed class ScriptDialogs : IScriptDialogPresenter, IDisposable
{
    readonly IDispatcher? _dispatcher;
    readonly Func<Window?> _ownerProvider;
    readonly AwAUI.Graphics.Bitmap? _icon;
    readonly Dictionary<int, Window> _toolTips = new();

    public ScriptDialogs(IDispatcher? dispatcher, Func<Window?> ownerProvider, AwAUI.Graphics.Bitmap? icon = null)
    {
        _dispatcher = dispatcher;
        _ownerProvider = ownerProvider ?? throw new ArgumentNullException(nameof(ownerProvider));
        _icon = icon;
    }

    public Task<string> ShowMessageBoxAsync(ScriptMessageBoxRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Window? owner = ResolveOwner();
        IReadOnlyList<string> buttons = ParseMessageBoxButtons(request.Options);
        string closeResult = DefaultMessageBoxCloseResult(buttons);
        string message = request.Text ?? string.Empty;
        string title = string.IsNullOrWhiteSpace(request.Title) ? "KeyDeck" : request.Title!;
        Size size = ComputeMessageBoxSize(message, buttons);
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        Window window = CreateDialogWindow(title, size, owner);
        string result = closeResult;
        var view = new ScriptMessageBoxView(message, buttons, value =>
        {
            result = value;
            CloseIfOpen(window);
        });
        window.Content = view;
        window.Opened += _ => view.FocusRoot();

        CancellationTokenSource? timeoutCts = null;
        if (request.TimeoutSeconds is int seconds && seconds > 0)
        {
            timeoutCts = new CancellationTokenSource();
            CancellationToken timeoutToken = timeoutCts.Token;
            _ = CloseAfterTimeoutAsync(window, TimeSpan.FromSeconds(seconds), timeoutToken, () => result = "Timeout");
        }

        window.Closed += _ =>
        {
            timeoutCts?.Cancel();
            completion.TrySetResult(result);
        };

        ShowWindow(window, owner, completion, cancellationToken);
        return completion.Task;
    }

    public Task<string?> ShowInputBoxAsync(ScriptInputBoxRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Window? owner = ResolveOwner();
        string prompt = request.Prompt ?? string.Empty;
        string title = string.IsNullOrWhiteSpace(request.Title) ? "KeyDeck" : request.Title!;
        string defaultValue = request.DefaultValue ?? string.Empty;
        bool isPassword = request.Options?.Contains("Password", StringComparison.OrdinalIgnoreCase) == true;
        Size size = ComputeInputBoxSize(prompt, defaultValue);
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);

        Window? window = null;
        string? result = null;
        void Complete(string? value)
        {
            result = value;
            if (window is not null)
                CloseIfOpen(window);
        }

        var view = new ScriptInputBoxView(
            prompt,
            defaultValue,
            isPassword,
            value => Complete(value),
            () => Complete(null));
        window = CreateDialogWindow(title, size, owner);
        window.Content = view;
        window.Opened += _ => view.FocusInput();
        window.Closed += _ => completion.TrySetResult(result);

        ShowWindow(window, owner, completion, cancellationToken);
        return completion.Task;
    }

    public async Task<IReadOnlyList<string>> ShowFileSelectAsync(
        ScriptFileSelectRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        StorageProvider files = GetStorageProvider();
        if (!files.IsSupported)
            return [];

        FilePickerOptions options = BuildFilePickerOptions(request);
        if (request.Save)
        {
            PickerResult<StorageFile> saved = await files.PickSaveFileAsync(options, cancellationToken).ConfigureAwait(false);
            if (!saved.IsOk || saved.Value is null)
                return [];
            string path = saved.Value.Path;
            return string.IsNullOrEmpty(path) ? [] : [path];
        }

        PickerResult<IReadOnlyList<StorageFile>> picked =
            await files.PickFilesAsync(options, cancellationToken).ConfigureAwait(false);
        if (!picked.IsOk || picked.Value is null)
            return [];

        var paths = new List<string>(picked.Value.Count);
        foreach (StorageFile file in picked.Value)
        {
            if (!string.IsNullOrEmpty(file.Path))
                paths.Add(file.Path);
        }

        return paths;
    }

    public async Task<string?> ShowFolderSelectAsync(
        ScriptFolderSelectRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        StorageProvider files = GetStorageProvider();
        if (!files.IsSupported)
            return null;

        var options = new FilePickerOptions
        {
            Title = string.IsNullOrWhiteSpace(request.Title) ? "选择文件夹" : request.Title!,
        };
        PickerResult<StorageFolder> picked =
            await files.PickFolderAsync(options, cancellationToken).ConfigureAwait(false);
        return picked.IsOk && picked.Value is { Path: { Length: > 0 } path } ? path : null;
    }

    public void ShowToolTip(ScriptToolTipRequest request)
    {
        ScriptToolTipRequest tip = request ?? throw new ArgumentNullException(nameof(request));
        int id = tip.Id <= 0 ? 1 : tip.Id;
        string text = tip.Text ?? string.Empty;
        if (text.Length == 0)
        {
            CloseToolTip(id);
            return;
        }

        CloseToolTip(id);

        int x = tip.X;
        int y = tip.Y;
        if (x == 0 && y == 0 && NativeMethods.GetCursorPos(out NativeMethods.POINT cursor))
        {
            x = cursor.X;
            y = cursor.Y;
        }

        Size size = ComputeToolTipSize(text);
        var window = new Window(new WindowOptions
        {
            Title = "KeyDeck ToolTip",
            Size = size,
            Position = new Point(x, y),
            Resizable = false,
            ShowInTaskbar = false,
            ShowActivated = false,
            CanActivate = false,
            Topmost = true,
            Decorations = WindowDecorations.None,
            Backdrop = WindowBackdrop.Acrylic,
            BackdropCornerRadius = 8,
            CornerPreference = WindowCornerPreference.Round,
            Theme = WindowTheme.Dark,
            StartupLocation = WindowStartupLocation.Manual,
            Icon = _icon,
        })
        {
            Content = new ScriptToolTipView(text),
        };

        _toolTips[id] = window;
        window.Closed += _ =>
        {
            if (_toolTips.TryGetValue(id, out Window? current) && ReferenceEquals(current, window))
                _toolTips.Remove(id);
        };
        window.Show();

        int durationMs = tip.DurationMs > 0 ? tip.DurationMs : 3000;
        _ = CloseToolTipAfterAsync(id, window, durationMs);
    }

    public void Dispose()
    {
        try
        {
            PostToUi(CloseAllToolTips);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    public static IReadOnlyList<string> ParseMessageBoxButtons(string? options)
    {
        string text = options ?? string.Empty;
        if (text.Contains("AbortRetryIgnore", StringComparison.OrdinalIgnoreCase))
            return ["Abort", "Retry", "Ignore"];
        if (text.Contains("YesNoCancel", StringComparison.OrdinalIgnoreCase))
            return ["Yes", "No", "Cancel"];
        if (text.Contains("RetryCancel", StringComparison.OrdinalIgnoreCase))
            return ["Retry", "Cancel"];
        if (text.Contains("YesNo", StringComparison.OrdinalIgnoreCase))
            return ["Yes", "No"];
        if (text.Contains("OKCancel", StringComparison.OrdinalIgnoreCase))
            return ["OK", "Cancel"];
        return ["OK"];
    }

    public static string DefaultMessageBoxCloseResult(IReadOnlyList<string> buttons)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        foreach (string button in buttons)
        {
            if (button.Equals("Cancel", StringComparison.OrdinalIgnoreCase))
                return "Cancel";
        }

        foreach (string button in buttons)
        {
            if (button.Equals("No", StringComparison.OrdinalIgnoreCase))
                return "No";
        }

        foreach (string button in buttons)
        {
            if (button.Equals("Ignore", StringComparison.OrdinalIgnoreCase))
                return "Ignore";
        }

        return buttons.Count > 0 ? buttons[0] : "OK";
    }

    public static IReadOnlyList<FilePickerFileType> ParseFileTypes(string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return [CreateFileType("所有文件", ["*"])];

        var results = new List<FilePickerFileType>();
        foreach (string group in SplitTopLevelGroups(filter.Trim()))
        {
            string trimmed = group.Trim();
            if (trimmed.Length == 0)
                continue;

            string name;
            string patternPart;
            int open = trimmed.IndexOf('(');
            int close = trimmed.LastIndexOf(')');
            if (open >= 0 && close > open)
            {
                name = trimmed[..open].Trim();
                patternPart = trimmed[(open + 1)..close];
            }
            else
            {
                name = trimmed;
                patternPart = trimmed;
            }

            var patterns = new List<string>();
            foreach (string token in patternPart.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (token.Length == 0)
                    continue;
                if (token.Contains('*') || token.Contains('?') || token.Contains('.'))
                    patterns.Add(token);
            }

            if (patterns.Count == 0)
                patterns.Add("*");
            if (name.Length == 0 || string.Equals(name, patternPart, StringComparison.Ordinal))
                name = string.Join(";", patterns);
            results.Add(CreateFileType(name, patterns));
        }

        if (results.Count == 0)
            results.Add(CreateFileType("所有文件", ["*"]));
        return results;
    }

    public static FilePickerOptions BuildFilePickerOptions(ScriptFileSelectRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var options = new FilePickerOptions
        {
            Title = string.IsNullOrWhiteSpace(request.Title) ? (request.Save ? "保存文件" : "选择文件") : request.Title!,
            AllowMultiple = request.Multiple && !request.Save,
        };
        foreach (FilePickerFileType fileType in ParseFileTypes(request.Filter))
            options.FileTypes.Add(fileType);
        return options;
    }

    static IEnumerable<string> SplitTopLevelGroups(string filter)
    {
        int depth = 0;
        int start = 0;
        for (int i = 0; i < filter.Length; i++)
        {
            char c = filter[i];
            if (c == '(')
            {
                depth++;
            }
            else if (c == ')' && depth > 0)
            {
                depth--;
            }
            else if (c == ',' && depth == 0)
            {
                yield return filter[start..i];
                start = i + 1;
            }
        }

        if (start <= filter.Length)
            yield return filter[start..];
    }

    static FilePickerFileType CreateFileType(string name, IEnumerable<string> patterns)
    {
        var fileType = new FilePickerFileType(name);
        foreach (string pattern in patterns)
            fileType.Patterns.Add(pattern);
        return fileType;
    }

    Window? ResolveOwner()
    {
        try
        {
            Window? owner = _ownerProvider();
            return owner is { IsClosed: false } ? owner : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    StorageProvider GetStorageProvider()
    {
        Window? owner = ResolveOwner();
        if (owner is not null)
            return owner.Platform.Files;
        return Application.Current?.Platform.Files ?? PlatformServices.Detached.Files;
    }

    Window CreateDialogWindow(string title, Size size, Window? owner, AwAUI.Graphics.Bitmap? icon = null)
    {
        bool useOwner = owner is { IsClosed: false, IsVisible: true };
        return new Window(new WindowOptions
        {
            Title = title,
            Size = size,
            Resizable = false,
            ShowInTaskbar = false,
            ShowActivated = true,
            Topmost = true,
            Decorations = WindowDecorations.None,
            Backdrop = WindowBackdrop.Acrylic,
            BackdropCornerRadius = 10,
            CornerPreference = WindowCornerPreference.Round,
            Theme = WindowTheme.Dark,
            StartupLocation = useOwner ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            Icon = icon ?? _icon,
        });
    }

    static void ShowWindow<T>(
        Window window,
        Window? owner,
        TaskCompletionSource<T> completion,
        CancellationToken cancellationToken) =>
        ShowWindowCore(window, owner, ex => completion.TrySetException(ex), () => completion.TrySetCanceled(), cancellationToken);

    static void ShowWindowCore(
        Window window,
        Window? owner,
        Action<Exception> fail,
        Action cancel,
        CancellationToken cancellationToken)
    {
        try
        {
            if (owner is { IsClosed: false, IsVisible: true })
            {
                Task modalTask = window.ShowDialogAsync(owner, cancellationToken);
                _ = ObserveModalAsync(modalTask, fail, cancel);
            }
            else
            {
                window.Show();
                window.Activate();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            fail(ex);
            CloseIfOpen(window);
        }
    }

    static async Task ObserveModalAsync(Task modalTask, Action<Exception> fail, Action cancel)
    {
        try
        {
            await modalTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            cancel();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            fail(ex);
        }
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

    async Task CloseAfterTimeoutAsync(Window window, TimeSpan delay, CancellationToken token, Action setResult)
    {
        try
        {
            await Task.Delay(delay, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        PostToUi(() =>
        {
            if (window.IsClosed)
                return;
            setResult();
            window.Close();
        });
    }

    async Task CloseToolTipAfterAsync(int id, Window window, int durationMs)
    {
        try
        {
            await Task.Delay(durationMs).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return;
        }

        PostToUi(() =>
        {
            if (!_toolTips.TryGetValue(id, out Window? current) || !ReferenceEquals(current, window))
                return;
            _toolTips.Remove(id);
            CloseIfOpen(window);
        });
    }

    void CloseToolTip(int id)
    {
        if (!_toolTips.Remove(id, out Window? window))
            return;
        CloseIfOpen(window);
    }

    void CloseAllToolTips()
    {
        if (_toolTips.Count == 0)
            return;
        Window[] windows = _toolTips.Values.ToArray();
        _toolTips.Clear();
        foreach (Window window in windows)
            CloseIfOpen(window);
    }

    void PostToUi(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
            action();
        else
            _dispatcher.Post(action);
    }

    static Size ComputeMessageBoxSize(string message, IReadOnlyList<string> buttons)
    {
        string normalized = message.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        int longest = 0;
        foreach (string line in lines)
            longest = Math.Max(longest, line.Length);

        int buttonWidth = Math.Max(1, buttons.Count) * 88 + 24;
        double width = Math.Clamp(320 + Math.Min(longest, 52) * 5.6, 340, 560);
        width = Math.Clamp(Math.Max(width, buttonWidth + 48), 340, 640);
        double height = Math.Clamp(132 + lines.Length * 20, 168, 420);
        return new Size((float)width, (float)height);
    }

    static Size ComputeInputBoxSize(string prompt, string defaultValue)
    {
        string normalized = prompt.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        int longest = defaultValue.Length;
        foreach (string line in lines)
            longest = Math.Max(longest, line.Length);

        double width = Math.Clamp(340 + Math.Min(longest, 44) * 4.4, 380, 540);
        double height = Math.Clamp(176 + lines.Length * 18, 190, 300);
        return new Size((float)width, (float)height);
    }

    static Size ComputeToolTipSize(string text)
    {
        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        int longest = 0;
        foreach (string line in lines)
            longest = Math.Max(longest, line.Length);

        double width = Math.Clamp(30 + Math.Min(longest, 56) * 7.2, 70, 430);
        double height = Math.Clamp(18 + lines.Length * 18, 30, 320);
        return new Size((float)width, (float)height);
    }
}

internal sealed class ScriptMessageBoxView : Component
{
    readonly string _message;
    readonly IReadOnlyList<string> _buttons;
    readonly Action<string> _complete;
    readonly Ref<Element> _rootRef = new();

    public ScriptMessageBoxView(string message, IReadOnlyList<string> buttons, Action<string> complete)
    {
        _message = message;
        _buttons = buttons;
        _complete = complete;
    }

    protected override string? GlobalStyleSheet => ScriptUiStyles.Css;

    public void FocusRoot() => _rootRef.Current?.Focus(new FocusOptions());

    protected override Node Build()
    {
        var actions = new Div { Class = "script-dialog-actions" };
        for (int i = 0; i < _buttons.Count; i++)
        {
            string button = _buttons[i];
            bool primary = i == 0;
            actions.Children.Add(new Div
            {
                Class = primary ? "script-btn is-primary" : "script-btn",
                OnClick = _ => _complete(button),
                Children = [new Text(button) { Class = "script-btn-text" }],
            });
        }

        return new Div
        {
            Ref = _rootRef,
            TabIndex = 0,
            Class = "script-dialog",
            OnKeyDown = OnKeyDown,
            Children =
            [
                new Text(_message) { Class = "script-dialog-message" },
                actions,
            ],
        };
    }

    void OnKeyDown(KeyEvent e)
    {
        if (e.Key == "Escape")
        {
            e.PreventDefault();
            e.StopPropagation();
            _complete(ScriptDialogs.DefaultMessageBoxCloseResult(_buttons));
        }
        else if (e.Key == "Enter" && _buttons.Count > 0)
        {
            e.PreventDefault();
            e.StopPropagation();
            _complete(_buttons[0]);
        }
    }
}

internal sealed class ScriptInputBoxView : Component
{
    readonly string _prompt;
    readonly string _defaultValue;
    readonly bool _isPassword;
    readonly Action<string> _accept;
    readonly Action _cancel;
    readonly Ref<Element> _inputRef = new();
    readonly Ref<Element> _rootRef = new();
    string _value;

    public ScriptInputBoxView(
        string prompt,
        string defaultValue,
        bool isPassword,
        Action<string> accept,
        Action cancel)
    {
        _prompt = prompt;
        _defaultValue = defaultValue;
        _isPassword = isPassword;
        _value = defaultValue;
        _accept = accept;
        _cancel = cancel;
    }

    protected override string? GlobalStyleSheet => ScriptUiStyles.Css;

    public void FocusInput() => _inputRef.Current?.Focus(new FocusOptions { SelectText = true });

    protected override Node Build()
    {
        NodeList children = [];
        if (_prompt.Length > 0)
            children.Add(new Text(_prompt) { Class = "script-dialog-prompt" });
        children.Add(new TextBox
        {
            Class = "script-input",
            DefaultText = _defaultValue,
            IsPassword = _isPassword,
            AcceptsReturn = false,
            TextChanged = value => _value = value ?? string.Empty,
            OnSubmit = _ => _accept(_value),
            Ref = _inputRef,
        });

        return new Div
        {
            Ref = _rootRef,
            TabIndex = 0,
            Class = "script-dialog",
            OnKeyDown = OnKeyDown,
            Children =
            [
                .. children,
                new Div
                {
                    Class = "script-dialog-actions",
                    Children =
                    [
                        new Div
                        {
                            Class = "script-btn",
                            OnClick = _ => _cancel(),
                            Children = [new Text("取消") { Class = "script-btn-text" }],
                        },
                        new Div
                        {
                            Class = "script-btn is-primary",
                            OnClick = _ => _accept(_value),
                            Children = [new Text("确定") { Class = "script-btn-text" }],
                        },
                    ],
                },
            ],
        };
    }

    void OnKeyDown(KeyEvent e)
    {
        if (e.Key == "Escape")
        {
            e.PreventDefault();
            e.StopPropagation();
            _cancel();
        }
    }
}

internal sealed class ScriptToolTipView : Component
{
    readonly string _text;

    public ScriptToolTipView(string text) => _text = text;

    protected override string? GlobalStyleSheet => ScriptUiStyles.Css;

    protected override Node Build() => new Div
    {
        Class = "script-tooltip",
        Children = [new Text(_text) { Class = "script-tooltip-text" }],
    };
}
