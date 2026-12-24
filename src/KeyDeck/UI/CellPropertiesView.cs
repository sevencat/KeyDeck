using AwAUI;
using AwAUI.Controls;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Core.Configuration;

namespace KeyDeck.UI;

/// <summary>Body of the CLaunch-style "项目属性" dialog: edits an App cell's launch fields or a Feature/Script cell's display name.</summary>
public sealed class CellPropertiesView : Component
{
    static readonly string[] WindowStateLabels = ["正常", "最大化", "最小化"];
    static readonly string[] PrivilegeLabels = ["普通用户", "管理员"];

    readonly ShortcutItem _item;
    readonly bool _isApp;
    readonly string? _targetName;
    readonly string? _unavailableReason;
    readonly Func<string?, ImageSource?> _iconLookup;
    readonly IDispatcher? _dispatcher;
    readonly Action<ShortcutItem> _apply;
    readonly Action? _closeRequested;
    readonly object _mountKey = new();

    readonly State<string> _name;
    readonly State<string> _filePath;
    readonly State<string> _arguments;
    readonly State<string> _workingDirectory;
    readonly State<string> _toolTip;
    readonly State<string> _iconLocation;
    readonly State<ImageSource?> _iconPreview;
    readonly State<string?> _message = new((string?)null);
    readonly State<int> _revision = new(0);
    readonly Ref<Element> _firstFieldRef = new();
    int _windowStateIndex;
    int _privilegeIndex;
    bool _closed;
    bool _busy;

    public CellPropertiesView(
        ShortcutItem item,
        PanelTarget? target,
        string? resolvedName,
        string? unavailableReason,
        Func<string?, ImageSource?> iconLookup,
        Action<ShortcutItem> apply,
        IDispatcher? dispatcher = null,
        Action? closeRequested = null)
    {
        _item = item ?? throw new ArgumentNullException(nameof(item));
        _isApp = item.Kind == PanelItemKind.App;
        _targetName = resolvedName ?? target?.Name;
        _unavailableReason = unavailableReason;
        _iconLookup = iconLookup ?? throw new ArgumentNullException(nameof(iconLookup));
        _apply = apply ?? throw new ArgumentNullException(nameof(apply));
        _dispatcher = dispatcher;
        _closeRequested = closeRequested;

        _name = new State<string>(item.Name ?? string.Empty);
        _filePath = new State<string>(item.TargetPath ?? string.Empty);
        _arguments = new State<string>(item.Arguments ?? string.Empty);
        _workingDirectory = new State<string>(item.WorkingDirectory ?? string.Empty);
        _toolTip = new State<string>(item.ToolTip ?? string.Empty);
        _iconLocation = new State<string>(item.IconLocation ?? string.Empty);
        _windowStateIndex = Enum.IsDefined(item.WindowState) ? (int)item.WindowState : 0;
        _privilegeIndex = item.RunAsAdmin ? 1 : 0;
        _iconPreview = new State<ImageSource?>(ResolveIcon(item.IconLocation, item.TargetPath));
    }

    protected override string? GlobalStyleSheet => CellPropertiesStyles.Css;

    public void HandleWindowClosed() => _closed = true;

    protected override Node Build()
    {
        _ = _revision.Value;
        UseEffect(() =>
        {
            _firstFieldRef.Current?.Focus(new FocusOptions { SelectText = true });
            return null;
        }, _mountKey);

        var fields = new NodeList();
        if (_isApp)
            BuildAppFields(fields);
        else
            BuildTargetFields(fields);

        var rootChildren = new NodeList
        {
            new Div { Class = "props-fields", Children = fields },
        };

        string? message = _message.Value;
        if (!string.IsNullOrEmpty(message))
            rootChildren.Add(new Div { Class = "props-message", Children = [new Text(message) { Class = "props-message" }] });

        rootChildren.Add(new Div
        {
            Class = "props-actions",
            Children =
            [
                BuildButton("取消", string.Empty, Cancel),
                BuildButton("确定", "is-primary", Confirm),
            ],
        });

        return new Div { Class = "props-root", Children = rootChildren };
    }

    void BuildAppFields(NodeList fields)
    {
        fields.Add(BuildRow("名称", new Input
        {
            Id = "keydeck-cell-name",
            Class = "props-input",
            Placeholder = "留空则使用文件名",
            Value = _name.Value,
            Ref = _firstFieldRef,
            OnInput = e =>
            {
                _name.Value = e.Value ?? string.Empty;
                _message.Value = null;
            },
        }));

        fields.Add(BuildRow("文件名", new Div
        {
            Class = "props-control",
            Children =
            [
                new Input
                {
                    Id = "keydeck-cell-path",
                    Class = "props-input",
                    Placeholder = @"C:\Program Files\App\app.exe",
                    Value = _filePath.Value,
                    OnInput = e =>
                    {
                        _filePath.Value = e.Value ?? string.Empty;
                        _message.Value = null;
                    },
                    OnSubmit = _ => Confirm(),
                },
                BuildButton("浏览…", string.Empty, () => _ = BrowseFileAsync()),
            ],
        }));

        fields.Add(BuildRow("参数", new Input
        {
            Id = "keydeck-cell-args",
            Class = "props-input",
            Placeholder = "可选，启动时传给程序的命令行参数",
            Value = _arguments.Value,
            OnInput = e =>
            {
                _arguments.Value = e.Value ?? string.Empty;
                _message.Value = null;
            },
            OnSubmit = _ => Confirm(),
        }));

        fields.Add(BuildRow("工作文件夹", new Input
        {
            Id = "keydeck-cell-workdir",
            Class = "props-input",
            Placeholder = "留空则使用程序所在文件夹",
            Value = _workingDirectory.Value,
            OnInput = e =>
            {
                _workingDirectory.Value = e.Value ?? string.Empty;
                _message.Value = null;
            },
            OnSubmit = _ => Confirm(),
        }));

        fields.Add(BuildRow("窗口状态", new ComboBox
        {
            Class = "props-combo",
            ItemsSource = WindowStateLabels.ToList(),
            ItemTemplate = item => new Text(item?.ToString() ?? string.Empty),
            SelectedIndex = _windowStateIndex,
            SelectedIndexChanged = index =>
            {
                _windowStateIndex = Math.Clamp(index, 0, WindowStateLabels.Length - 1);
                _revision.Value++;
            },
        }));

        fields.Add(BuildRow("权限级别", new ComboBox
        {
            Class = "props-combo",
            ItemsSource = PrivilegeLabels.ToList(),
            ItemTemplate = item => new Text(item?.ToString() ?? string.Empty),
            SelectedIndex = _privilegeIndex,
            SelectedIndexChanged = index =>
            {
                _privilegeIndex = Math.Clamp(index, 0, PrivilegeLabels.Length - 1);
                _revision.Value++;
            },
        }));

        fields.Add(BuildRow("工具提示", new Input
        {
            Id = "keydeck-cell-tooltip",
            Class = "props-input",
            Placeholder = "鼠标悬停在格子上时显示，留空则不显示",
            Value = _toolTip.Value,
            OnInput = e =>
            {
                _toolTip.Value = e.Value ?? string.Empty;
                _message.Value = null;
            },
            OnSubmit = _ => Confirm(),
        }));

        fields.Add(BuildRow("图标", BuildIconEditor()));
    }

    Node BuildIconEditor()
    {
        string displayName = DisplayNameForIcon();
        ImageSource? preview = _iconPreview.Value;
        Node iconBox;
        if (preview is not null)
        {
            iconBox = new Div
            {
                Class = "props-icon-box",
                Children = [new Image { Source = preview, Width = 28, Height = 28, Alt = displayName }],
            };
        }
        else
        {
            string initial = string.IsNullOrWhiteSpace(displayName) ? "?" : displayName.Trim()[..1];
            iconBox = new Div
            {
                Class = "props-icon-box",
                Children =
                [
                    new Div
                    {
                        Class = "props-icon-fallback",
                        Style = $"background-color: {IconFallback.ColorFor(displayName)};",
                        Children = [new Text(initial) { Class = "props-icon-initial" }],
                    },
                ],
            };
        }

        string iconPath = _iconLocation.Value.Trim();
        bool hasOverride = iconPath.Length > 0;
        return new Div
        {
            Class = "props-control",
            Children =
            [
                iconBox,
                new Text(hasOverride ? iconPath : "默认（使用程序图标）") { Class = "props-icon-path" },
                BuildButton("更改图标…", string.Empty, () => _ = BrowseIconAsync()),
                BuildButton("恢复默认", hasOverride ? string.Empty : "is-disabled", ClearIcon),
            ],
        };
    }

    void BuildTargetFields(NodeList fields)
    {
        string typeName = _item.Kind == PanelItemKind.Script ? "脚本" : "功能";
        string targetDisplay = _targetName
            ?? (_unavailableReason is { Length: > 0 }
                ? $"不可用（{_unavailableReason}）"
                : (string.IsNullOrWhiteSpace(_item.TargetId) ? "未知" : _item.TargetId!));
        if (!string.IsNullOrWhiteSpace(_unavailableReason) && _targetName is not null)
            targetDisplay = $"{_targetName}（不可用：{_unavailableReason}）";

        fields.Add(BuildRow("类型", new Text(typeName) { Class = "props-value" }));
        fields.Add(BuildRow("目标", new Text(targetDisplay) { Class = "props-value" }));
        fields.Add(BuildRow("显示名称", new Input
        {
            Id = "keydeck-cell-name",
            Class = "props-input",
            Placeholder = "留空则使用目标名称",
            Value = _name.Value,
            Ref = _firstFieldRef,
            OnInput = e =>
            {
                _name.Value = e.Value ?? string.Empty;
                _message.Value = null;
            },
            OnSubmit = _ => Confirm(),
        }));
        fields.Add(new Text("删除只会从右侧面板移除该格子，不会删除功能或脚本本身。")
        {
            Class = "props-hint",
        });
    }

    static Div BuildRow(string label, Node control) => new()
    {
        Class = "props-row",
        Children =
        [
            new Text(label) { Class = "props-label" },
            control,
        ],
    };

    static Div BuildButton(string label, string extraClass, Action onClick) => new()
    {
        Class = string.IsNullOrEmpty(extraClass) ? "props-btn" : $"props-btn {extraClass}",
        OnClick = _ => onClick(),
        Children = [new Text(label) { Class = "props-btn-text" }],
    };

    string DisplayNameForIcon()
    {
        string name = _name.Peek().Trim();
        if (name.Length > 0) return name;
        string path = _filePath.Peek().Trim().Trim('"').Trim();
        if (path.Length == 0) return _targetName ?? string.Empty;
        return ShortcutItemFactory.NameFromPath(path, Directory.Exists(path));
    }

    ImageSource? ResolveIcon(string? iconLocation, string? targetPath)
    {
        if (!string.IsNullOrWhiteSpace(iconLocation))
        {
            ImageSource? custom = _iconLookup(iconLocation.Trim());
            if (custom is not null) return custom;
        }
        return string.IsNullOrWhiteSpace(targetPath) ? null : _iconLookup(targetPath.Trim());
    }

    void Confirm()
    {
        if (_closed) return;
        if (_isApp)
            ConfirmApp();
        else
            ConfirmTarget();
    }

    void ConfirmApp()
    {
        string rawPath = _filePath.Peek().Trim().Trim('"').Trim();
        if (rawPath.Length == 0)
        {
            _message.Value = "文件名不能为空";
            return;
        }

        string targetPath = rawPath;
        if (!rawPath.Contains("://", StringComparison.Ordinal))
        {
            try
            {
                targetPath = Path.GetFullPath(rawPath);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                _message.Value = "文件名格式无效";
                return;
            }
        }

        var updated = new ShortcutItem
        {
            Kind = PanelItemKind.App,
            Name = _name.Peek().Trim(),
            TargetPath = targetPath,
            Arguments = NullIfWhiteSpace(_arguments.Peek()),
            WorkingDirectory = NullIfWhiteSpace(_workingDirectory.Peek()),
            RunAsAdmin = _privilegeIndex == 1,
            WindowState = (PanelWindowState)Math.Clamp(_windowStateIndex, 0, WindowStateLabels.Length - 1),
            ToolTip = NullIfWhiteSpace(_toolTip.Peek()),
            IconLocation = NullIfWhiteSpace(_iconLocation.Peek()),
        };
        ApplyAndClose(updated);
    }

    void ConfirmTarget()
    {
        var updated = new ShortcutItem
        {
            Kind = _item.Kind,
            TargetId = _item.TargetId,
            TargetPath = _item.TargetPath,
            Arguments = _item.Arguments,
            WorkingDirectory = _item.WorkingDirectory,
            Name = _name.Peek().Trim(),
        };
        ApplyAndClose(updated);
    }

    void ApplyAndClose(ShortcutItem updated)
    {
        try
        {
            _apply(updated);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _message.Value = $"保存失败：{ex.Message}";
            return;
        }
        Close();
    }

    void Cancel() => Close();

    void Close()
    {
        if (_closed) return;
        _closed = true;
        _closeRequested?.Invoke();
    }

    async Task BrowseFileAsync()
    {
        if (_closed || _busy) return;
        try
        {
            StorageProvider files = Application.Current?.Platform.Files ?? PlatformServices.Detached.Files;
            if (!files.IsSupported)
            {
                SetMessage("当前环境不支持文件选择");
                return;
            }

            _busy = true;
            var options = new FilePickerOptions
            {
                Title = "选择文件",
                AllowMultiple = false,
            };
            var common = new FilePickerFileType("常用程序 (*.exe;*.lnk;*.bat;*.cmd)");
            common.Patterns.Add("*.exe");
            common.Patterns.Add("*.lnk");
            common.Patterns.Add("*.bat");
            common.Patterns.Add("*.cmd");
            options.FileTypes.Add(common);
            var all = new FilePickerFileType("所有文件 (*)");
            all.Patterns.Add("*");
            options.FileTypes.Add(all);

            PickerResult<IReadOnlyList<StorageFile>> picked = await files.PickFilesAsync(options).ConfigureAwait(false);
            RunOnUi(() =>
            {
                _busy = false;
                if (_closed) return;
                if (picked.IsOk && picked.Value is { Count: > 0 } list && !string.IsNullOrWhiteSpace(list[0].Path))
                {
                    string path = list[0].Path;
                    _filePath.Value = path;
                    _message.Value = null;
                    _iconPreview.Value = ResolveIcon(_iconLocation.Peek(), path);
                    if (string.IsNullOrWhiteSpace(_name.Peek()))
                        _name.Value = ShortcutItemFactory.NameFromPath(path, Directory.Exists(path));
                }
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() =>
            {
                _busy = false;
                SetMessage($"选择文件失败：{ex.Message}");
            });
        }
    }

    async Task BrowseIconAsync()
    {
        if (_closed || _busy) return;
        try
        {
            StorageProvider files = Application.Current?.Platform.Files ?? PlatformServices.Detached.Files;
            if (!files.IsSupported)
            {
                SetMessage("当前环境不支持文件选择");
                return;
            }

            _busy = true;
            var options = new FilePickerOptions
            {
                Title = "选择图标文件",
                AllowMultiple = false,
            };
            var iconTypes = new FilePickerFileType("图标与程序 (*.ico;*.exe;*.dll)");
            iconTypes.Patterns.Add("*.ico");
            iconTypes.Patterns.Add("*.exe");
            iconTypes.Patterns.Add("*.dll");
            options.FileTypes.Add(iconTypes);
            var all = new FilePickerFileType("所有文件 (*)");
            all.Patterns.Add("*");
            options.FileTypes.Add(all);

            PickerResult<IReadOnlyList<StorageFile>> picked = await files.PickFilesAsync(options).ConfigureAwait(false);
            RunOnUi(() =>
            {
                _busy = false;
                if (_closed) return;
                if (picked.IsOk && picked.Value is { Count: > 0 } list && !string.IsNullOrWhiteSpace(list[0].Path))
                {
                    string path = list[0].Path;
                    _iconLocation.Value = path;
                    _iconPreview.Value = ResolveIcon(path, _filePath.Peek());
                    _message.Value = null;
                }
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            RunOnUi(() =>
            {
                _busy = false;
                SetMessage($"选择图标失败：{ex.Message}");
            });
        }
    }

    void ClearIcon()
    {
        if (_closed) return;
        if (_iconLocation.Peek().Length == 0) return;
        _iconLocation.Value = string.Empty;
        _iconPreview.Value = ResolveIcon(null, _filePath.Peek());
    }

    void SetMessage(string? message) => _message.Value = message;

    static string? NullIfWhiteSpace(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return value.Trim();
    }

    void RunOnUi(Action action)
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Post(action);
        else
            action();
    }
}
