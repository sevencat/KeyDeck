using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Core.Configuration;

namespace KeyDeck.UI.Settings;

/// <summary>Body of the CLaunch import window: manual ini path selection, overwrite confirmation and result feedback.</summary>
public sealed class CLaunchImportView : Component
{
    readonly Func<string, CLaunchImportResult> _import;
    readonly IDispatcher? _dispatcher;
    readonly Action? _closeRequested;
    readonly State<string> _path;
    readonly State<int> _revision = new(0);
    readonly State<string?> _message = new((string?)null);
    readonly State<bool> _messageIsError = new(false);
    bool _closed;
    bool _busy;

    public CLaunchImportView(
        Func<string, CLaunchImportResult> import,
        string? defaultPath = null,
        IDispatcher? dispatcher = null,
        Action? closeRequested = null)
    {
        _import = import ?? throw new ArgumentNullException(nameof(import));
        _dispatcher = dispatcher;
        _closeRequested = closeRequested;
        _path = new State<string>(defaultPath ?? string.Empty);
    }

    protected override string? GlobalStyleSheet => SettingsStyles.Css;

    public void HandleWindowClosed() => _closed = true;

    protected override Node Build()
    {
        _ = _revision.Value;
        string? message = _message.Value;

        var children = new NodeList
        {
            new Text("导入 CLaunch 配置") { Class = "import-title" },
            new Text("选择 CLaunch.ini 后，会用它里面的分组和按钮覆盖当前右侧面板（左右/上下布局与比例保留）。")
            {
                Class = "import-desc",
            },
            new Div
            {
                Class = "import-field",
                Children =
                [
                    new Text("CLaunch.ini 路径") { Class = "import-label" },
                    new Input
                    {
                        Id = "keydeck-import-path",
                        Class = "import-input",
                        Placeholder = @"例如 D:\system\claunch\Data\CLaunch.ini",
                        Value = _path.Value,
                        OnInput = e => _path.Value = e.Value ?? string.Empty,
                        OnSubmit = _ => StartImport(),
                    },
                ],
            },
            new Text(@"本机 CLaunch 配置默认位于 D:\system\claunch\Data。可直接修改上方路径，或点击「选择 ini…」手工选取。")
            {
                Class = "import-hint",
            },
        };

        if (!string.IsNullOrEmpty(message))
        {
            children.Add(new Div
            {
                Class = _messageIsError.Value ? "import-message is-error" : "import-message is-success",
                Children = [new Text(message) { Class = "import-message-text" }],
            });
        }

        children.Add(new Div
        {
            Class = "import-actions",
            Children =
            [
                BuildButton("选择 ini…", "import-btn", () => _ = BrowseAsync()),
                BuildButton("取消", "import-btn", Close),
                BuildButton("导入并覆盖", "import-btn is-primary", StartImport),
            ],
        });

        return new Div { Class = "import-root", Children = children };
    }

    static Div BuildButton(string label, string cssClass, Action onClick) => new()
    {
        Class = cssClass,
        OnClick = _ => onClick(),
        Children = [new Text(label) { Class = "import-btn-text" }],
    };

    void Close()
    {
        if (_closeRequested is not null)
            _closeRequested();
        else
            _closed = true;
    }

    void StartImport()
    {
        if (_closed || _busy)
            return;

        string raw = (_path.Value ?? string.Empty).Trim();
        if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
            raw = raw[1..^1].Trim();
        if (raw.Length == 0)
        {
            SetMessage("请先选择或填写 CLaunch.ini 路径。", isError: true);
            return;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(raw);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            SetMessage("路径格式无效。", isError: true);
            return;
        }
        if (!File.Exists(fullPath))
        {
            SetMessage($"文件不存在：{fullPath}", isError: true);
            return;
        }
        _path.Value = fullPath;

        try
        {
            CLaunchImportResult result = _import(fullPath);
            SetMessage(result.Summary, isError: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            SetMessage($"导入失败：{ex.Message}", isError: true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SetMessage($"导入失败：{ex.Message}", isError: true);
        }
    }

    async Task BrowseAsync()
    {
        if (_closed || _busy)
            return;

        try
        {
            StorageProvider files = Application.Current?.Platform.Files ?? PlatformServices.Detached.Files;
            if (!files.IsSupported)
            {
                SetMessage("当前环境不支持文件选择。", isError: true);
                return;
            }

            _busy = true;
            var options = new FilePickerOptions
            {
                Title = "选择 CLaunch.ini",
                AllowMultiple = false,
            };
            var iniType = new FilePickerFileType("CLaunch 配置 (*.ini)");
            iniType.Patterns.Add("*.ini");
            options.FileTypes.Add(iniType);
            var allType = new FilePickerFileType("所有文件 (*)");
            allType.Patterns.Add("*");
            options.FileTypes.Add(allType);

            PickerResult<IReadOnlyList<StorageFile>> picked = await files.PickFilesAsync(options).ConfigureAwait(false);
            RunOnUi(() =>
            {
                _busy = false;
                if (_closed)
                    return;
                if (picked.IsOk && picked.Value is { Count: > 0 } list && !string.IsNullOrWhiteSpace(list[0].Path))
                {
                    _path.Value = list[0].Path;
                    SetMessage(null, isError: false);
                }
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() =>
            {
                _busy = false;
                SetMessage($"选择文件失败：{ex.Message}", isError: true);
            });
        }
    }

    void SetMessage(string? message, bool isError)
    {
        _message.Value = message;
        _messageIsError.Value = isError;
        _revision.Value++;
    }

    void RunOnUi(Action action)
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Post(action);
        else
            action();
    }
}
