using System.Globalization;
using AHK;
using AwAUI.Controls;
using AwAUI.Threading;
using AwAUI.UI;
using KeyDeck.Core.Search;
using KeyDeck.Storage.Records;

namespace KeyDeck.UI.Scripts;

/// <summary>
/// Body of the script manager window: script list, create/edit/rename/save/delete/rescan and
/// read-only view of the built-in script, rendered with AwAUI controls.
/// </summary>
public sealed class ScriptManagerView : Component
{
    readonly Func<IReadOnlyList<ScriptRecord>> _list;
    readonly Func<string?, string, string, ScriptRecord> _save;
    readonly Func<string, bool> _delete;
    readonly Func<IReadOnlyList<ScriptRecord>> _reload;
    readonly Func<string?>? _openFolder;
    readonly string _scriptsDirectory;
    readonly Func<string, IReadOnlyList<string>, CancellationToken, Task<ScriptResult>>? _execute;
    readonly Func<string, string, ScriptRecord>? _rename;
    readonly IDispatcher? _dispatcher;
    readonly Action? _openHelp;
    readonly State<int> _revision = new(0);
    readonly State<string?> _message = new((string?)null);
    readonly State<string> _messageTone = new("info");

    List<ScriptRecord> _scripts;
    string? _selectedId;
    bool _creating;
    bool _executing;
    bool _renaming;
    string _editFileName = string.Empty;
    string _editSource = string.Empty;
    string _editArgs = string.Empty;
    string _renameFileName = string.Empty;
    string? _confirmDeleteId;
    bool _closed;

    public ScriptManagerView(
        Func<IReadOnlyList<ScriptRecord>> list,
        Func<string?, string, string, ScriptRecord> save,
        Func<string, bool> delete,
        Func<IReadOnlyList<ScriptRecord>> reload,
        Func<string?>? openFolder,
        string scriptsDirectory,
        Func<string, IReadOnlyList<string>, CancellationToken, Task<ScriptResult>>? execute = null,
        Func<string, string, ScriptRecord>? rename = null,
        IDispatcher? dispatcher = null,
        Action? openHelp = null)
    {
        _list = list ?? throw new ArgumentNullException(nameof(list));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _delete = delete ?? throw new ArgumentNullException(nameof(delete));
        _reload = reload ?? throw new ArgumentNullException(nameof(reload));
        _openFolder = openFolder;
        _scriptsDirectory = scriptsDirectory ?? string.Empty;
        _execute = execute;
        _rename = rename;
        _dispatcher = dispatcher;
        _openHelp = openHelp;
        _scripts = _list().ToList();
        if (_scripts.Count > 0)
        {
            ScriptRecord initial = _scripts.FirstOrDefault(record => !record.IsBuiltin) ?? _scripts[0];
            LoadEditor(initial);
        }
    }

    protected override string? GlobalStyleSheet => ScriptManagerStyles.Css;

    public void HandleWindowClosed() => _closed = true;

    protected override Node Build()
    {
        _ = _revision.Value;
        ScriptRecord? selected = _creating || _selectedId is null ? null : FindRecord(_selectedId);
        bool selectedBuiltin = selected is { IsBuiltin: true };
        bool hasEditor = _creating || selected is not null;
        string? message = _message.Value;

        var root = new Div { Class = "script-root" };

        root.Children.Add(new Div
        {
            Class = "script-header",
            Children =
            [
                new Div
                {
                    Class = "script-header-meta",
                    Children =
                    [
                        new Text("脚本管理") { Class = "script-title" },
                        new Text($"脚本目录：{_scriptsDirectory}") { Class = "script-desc" },
                        new Text("保存后立即生效并同步到搜索与面板选择器；也可在外部编辑脚本目录中的 .ahk 文件后点击「重新扫描」。")
                        {
                            Class = "script-hint",
                        },
                    ],
                },
                new Div
                {
                    Class = "script-header-actions",
                    Children =
                    [
                        BuildButton("内置函数与语法", "script-btn", () => _openHelp?.Invoke(), enabled: _openHelp is not null),
                        BuildButton("打开脚本文件夹", "script-btn", OpenFolder, enabled: _openFolder is not null),
                        BuildButton("重新扫描", "script-btn", ReloadScripts),
                    ],
                },
            ],
        });

        if (!string.IsNullOrEmpty(message))
        {
            root.Children.Add(new Div
            {
                Class = "script-message is-" + _messageTone.Value,
                Children = [new Text(message) { Class = "script-message-text" }],
            });
        }

        var body = new Div { Class = "script-body" };
        body.Children.Add(BuildSidebar());
        body.Children.Add(BuildEditor(selected, selectedBuiltin, hasEditor));
        root.Children.Add(body);

        return root;
    }

    Node BuildSidebar()
    {
        var list = new Div { Class = "script-list" };
        if (_scripts.Count == 0)
        {
            list.Children.Add(new Text("暂无脚本") { Class = "script-list-empty" });
        }
        foreach (ScriptRecord record in _scripts)
        {
            string id = record.Id;
            bool isSelected = !_creating && string.Equals(record.Id, _selectedId, StringComparison.Ordinal);
            string title = string.IsNullOrWhiteSpace(record.Name) ? record.FileName : record.Name;
            string meta = record.IsBuiltin
                ? $"内置 · {record.FileName}"
                : !ScriptFileExists(record) ? $"{record.FileName} · 文件未找到" : record.FileName;
            list.Children.Add(new Div
            {
                Class = isSelected ? "script-item is-selected" : "script-item",
                OnClick = _ => SelectScript(id),
                Children =
                [
                    new Text(title) { Class = "script-item-title" },
                    new Text(meta) { Class = "script-item-meta" },
                ],
            });
        }

        return new Div
        {
            Class = "script-sidebar",
            Children =
            [
                new Div
                {
                    Class = "script-side-head",
                    Children =
                    [
                        new Text($"脚本（{_scripts.Count}）") { Class = "script-side-heading" },
                        BuildButton("＋ 新建", "script-btn script-btn-small", BeginCreate),
                    ],
                },
                new ScrollViewer
                {
                    Class = "script-list-scroll",
                    VerticalScroll = true,
                    HorizontalScroll = false,
                    Content = list,
                },
            ],
        };
    }

    Node BuildEditor(ScriptRecord? selected, bool selectedBuiltin, bool hasEditor)
    {
        var editor = new Div { Class = "script-editor" };
        if (!hasEditor)
        {
            editor.Children.Add(new Div
            {
                Class = "script-empty",
                Children =
                [
                    new Text("从左侧选择一个脚本查看或编辑，或点击「＋ 新建」创建脚本。")
                    {
                        Class = "script-empty-text",
                    },
                ],
            });
            return editor;
        }

        bool readOnly = selectedBuiltin;
        string title = _creating
            ? "新建脚本"
            : selectedBuiltin
                ? $"{DisplayName(selected!)}（内置，只读）"
                : $"编辑：{DisplayName(selected!)}";
        editor.Children.Add(new Text(title) { Class = "script-editor-title" });

        editor.Children.Add(new Div
        {
            Class = "script-field",
            Children =
            [
                new Text("文件名") { Class = "script-label" },
                new TextBox
                {
                    Class = "script-filename",
                    Text = _editFileName,
                    Watermark = "例如 hello.ahk（省略扩展名时自动补 .ahk）",
                    IsReadOnly = readOnly,
                    TextChanged = value => _editFileName = value ?? string.Empty,
                },
            ],
        });

        if (_renaming && !_creating && selected is { IsBuiltin: false } && _rename is not null)
        {
            editor.Children.Add(new Div
            {
                Class = "script-field",
                Children =
                [
                    new Text("重命名（新文件名，省略扩展名时自动补 .ahk）") { Class = "script-label" },
                    new Div
                    {
                        Class = "script-rename-row",
                        Children =
                        [
                            new TextBox
                            {
                                Class = "script-filename",
                                Text = _renameFileName,
                                Watermark = "例如 gs.ahk",
                                TextChanged = value => _renameFileName = value ?? string.Empty,
                            },
                            BuildButton("确认重命名", "script-btn is-primary", ConfirmRename),
                            BuildButton("取消", "script-btn", CancelRename),
                        ],
                    },
                ],
            });
        }

        var sourceBox = new TextBox
        {
            Class = "script-source",
            Text = _editSource,
            AcceptsReturn = true,
            IsReadOnly = readOnly,
            Watermark = readOnly ? string.Empty : "输入 AutoHotkey v2 脚本内容；首个以 ; 开头的注释行会作为脚本说明",
            TextChanged = value => _editSource = value ?? string.Empty,
        };
        editor.Children.Add(new Div
        {
            Class = "script-field script-source-field",
            Children =
            [
                new Text(readOnly ? "脚本内容（内置脚本不可修改）" : "脚本内容") { Class = "script-label" },
                new ScrollViewer
                {
                    Class = "script-source-wrap",
                    VerticalScroll = true,
                    HorizontalScroll = false,
                    Content = sourceBox,
                },
            ],
        });

        editor.Children.Add(new Div
        {
            Class = "script-field",
            Children =
            [
                new Text("执行参数（可选，空格分隔并传给 A_Args）") { Class = "script-label" },
                new TextBox
                {
                    Class = "script-args",
                    Text = _editArgs,
                    IsReadOnly = readOnly,
                    Watermark = readOnly ? string.Empty : "例如 测试 或 \"hello world\"",
                    TextChanged = value => _editArgs = value ?? string.Empty,
                },
            ],
        });

        bool confirmingDelete = !_creating && selected is not null
            && _confirmDeleteId is not null
            && string.Equals(_confirmDeleteId, selected.Id, StringComparison.Ordinal);
        var actions = new NodeList();
        if (_execute is not null)
        {
            actions.Add(BuildButton(
                _executing ? "执行中…" : "执行",
                "script-btn",
                () => _ = ExecuteCurrentAsync(),
                enabled: !readOnly && !_executing));
        }
        if (_rename is not null && !_creating && selected is { IsBuiltin: false })
            actions.Add(BuildButton(_renaming ? "取消重命名" : "重命名", "script-btn", ToggleRename));
        if (!_creating && selected is { IsBuiltin: false })
            actions.Add(BuildButton("还原", "script-btn", ResetEditor));
        actions.Add(BuildButton(
            confirmingDelete ? "确认删除" : "删除",
            confirmingDelete ? "script-btn is-danger" : "script-btn",
            DeleteCurrent,
            enabled: !_creating && selected is { IsBuiltin: false }));
        actions.Add(BuildButton(
            "保存",
            "script-btn is-primary",
            SaveCurrent,
            enabled: !readOnly));
        editor.Children.Add(new Div { Class = "script-actions", Children = actions });
        return editor;
    }

    static AwAUI.Controls.Button BuildButton(string label, string cssClass, Action onClick, bool enabled = true) => new()
    {
        Class = cssClass,
        IsEnabled = enabled,
        OnClick = _ => onClick(),
        Children = [new Text(label) { Class = "script-btn-text" }],
    };

    string DisplayName(ScriptRecord record) =>
        string.IsNullOrWhiteSpace(record.Name) ? record.FileName : record.Name;

    ScriptRecord? FindRecord(string scriptId) =>
        _scripts.FirstOrDefault(record => string.Equals(record.Id, scriptId, StringComparison.Ordinal));

    bool ScriptFileExists(ScriptRecord record)
    {
        if (string.IsNullOrWhiteSpace(record.FileName))
            return false;
        try
        {
            return File.Exists(Path.Combine(_scriptsDirectory, record.FileName));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            return false;
        }
    }

    void LoadEditor(ScriptRecord record)
    {
        _selectedId = record.Id;
        _creating = false;
        _renaming = false;
        _confirmDeleteId = null;
        _editFileName = record.FileName;
        _editSource = record.Source;
    }

    void SelectScript(string scriptId)
    {
        if (_closed)
            return;
        ScriptRecord? record = FindRecord(scriptId);
        if (record is null)
            return;
        LoadEditor(record);
        _editArgs = string.Empty;
        _message.Value = null;
        _messageTone.Value = "info";
        _revision.Value++;
    }

    void BeginCreate()
    {
        if (_closed)
            return;
        _creating = true;
        _renaming = false;
        _selectedId = null;
        _confirmDeleteId = null;
        _editFileName = string.Empty;
        _editSource = string.Empty;
        _editArgs = string.Empty;
        _message.Value = null;
        _messageTone.Value = "info";
        _revision.Value++;
    }

    void ResetEditor()
    {
        if (_closed || _creating || _selectedId is null)
            return;
        ScriptRecord? record = FindRecord(_selectedId);
        if (record is null)
            return;
        LoadEditor(record);
        _editArgs = string.Empty;
        _message.Value = null;
        _messageTone.Value = "info";
        _revision.Value++;
    }

    void ToggleRename()
    {
        if (_closed || _creating || _selectedId is null || _rename is null)
            return;
        ScriptRecord? record = FindRecord(_selectedId);
        if (record is null || record.IsBuiltin)
            return;
        if (_renaming)
        {
            _renaming = false;
            _revision.Value++;
            return;
        }
        _renaming = true;
        _renameFileName = record.FileName;
        _revision.Value++;
    }

    void CancelRename()
    {
        if (_closed || !_renaming)
            return;
        _renaming = false;
        _revision.Value++;
    }

    void ConfirmRename()
    {
        if (_closed || _creating || _selectedId is null || _rename is null)
            return;
        ScriptRecord? selected = FindRecord(_selectedId);
        if (selected is null)
            return;
        if (selected.IsBuiltin)
        {
            SetMessage("内置脚本不可重命名。", "error");
            return;
        }
        string newFileName = _renameFileName.Trim();
        if (newFileName.Length == 0)
        {
            SetMessage("请输入新的脚本文件名。", "error");
            return;
        }
        try
        {
            ScriptRecord renamed = _rename(selected.Id, newFileName);
            _scripts = _list().ToList();
            _creating = false;
            _renaming = false;
            _confirmDeleteId = null;
            _selectedId = renamed.Id;
            _editFileName = renamed.FileName;
            SetMessage(
                $"已重命名脚本为「{DisplayName(renamed)}」（{renamed.FileName}），已同步到搜索与面板选择器。",
                "success");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SetMessage($"重命名失败：{ex.Message}", "error");
        }
    }

    async Task ExecuteCurrentAsync()
    {
        if (_closed || _execute is null || _executing)
            return;
        if (!_creating && _selectedId is not null && FindRecord(_selectedId) is { IsBuiltin: true })
        {
            SetMessage("内置脚本不可执行测试。", "error");
            return;
        }
        string source = _editSource;
        if (string.IsNullOrWhiteSpace(source))
        {
            SetMessage("请输入脚本内容后再执行。", "error");
            return;
        }

        IReadOnlyList<string> args = SearchQueryParser.SplitArguments(_editArgs);
        _executing = true;
        SetMessage("正在执行脚本…", "info");
        try
        {
            ScriptResult result = await _execute(source, args, CancellationToken.None).ConfigureAwait(false);
            Post(() =>
            {
                _executing = false;
                if (_closed)
                    return;
                SetMessage(FormatExecutionResult(result), result.ExitCode == 0 ? "success" : "warn");
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Post(() =>
            {
                _executing = false;
                if (_closed)
                    return;
                SetMessage($"执行失败：{ex.Message}", "error");
            });
        }
    }

    static string FormatExecutionResult(ScriptResult result)
    {
        string elapsed = result.Elapsed.TotalMilliseconds.ToString("0.#", CultureInfo.InvariantCulture);
        string returnValue = result.ReturnValue switch
        {
            null => "（空）",
            string text => text.Length == 0 ? "（空字符串）" : text,
            _ => Convert.ToString(result.ReturnValue, CultureInfo.InvariantCulture) ?? string.Empty,
        };
        if (returnValue.Length > 240)
            returnValue = returnValue[..240] + "…";
        return $"执行完成：退出码 {result.ExitCode}，耗时 {elapsed} ms，返回值：{returnValue}";
    }

    void Post(Action action)
    {
        if (_dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Post(action);
        else
            action();
    }

    void SaveCurrent()
    {
        if (_closed)
            return;
        if (!_creating && _selectedId is not null && FindRecord(_selectedId) is { IsBuiltin: true })
        {
            SetMessage("内置脚本不可编辑。", "error");
            return;
        }

        bool wasCreating = _creating;
        try
        {
            ScriptRecord saved = _save(wasCreating ? null : _selectedId, _editFileName, _editSource);
            _scripts = _list().ToList();
            LoadEditor(saved);
            SetMessage(
                $"{(wasCreating ? "已创建" : "已保存")}脚本「{DisplayName(saved)}」（{saved.FileName}），已同步到搜索与面板选择器。",
                "success");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SetMessage($"保存失败：{ex.Message}", "error");
        }
    }

    void DeleteCurrent()
    {
        if (_closed || _creating || _selectedId is null)
            return;
        ScriptRecord? selected = FindRecord(_selectedId);
        if (selected is null)
            return;
        if (selected.IsBuiltin)
        {
            SetMessage("内置脚本不可删除。", "error");
            return;
        }
        if (!string.Equals(_confirmDeleteId, selected.Id, StringComparison.Ordinal))
        {
            _confirmDeleteId = selected.Id;
            SetMessage($"再点击一次「确认删除」将删除脚本文件 {selected.FileName}（脚本数据与机密保留）。", "warn");
            return;
        }

        _confirmDeleteId = null;
        try
        {
            _delete(selected.Id);
            _scripts = _list().ToList();
            _creating = false;
            ScriptRecord? next = _scripts.FirstOrDefault(record => !record.IsBuiltin) ?? _scripts.FirstOrDefault();
            if (next is not null)
                LoadEditor(next);
            else
            {
                _selectedId = null;
                _editFileName = string.Empty;
                _editSource = string.Empty;
            }
            SetMessage($"已删除脚本「{DisplayName(selected)}」（{selected.FileName}），脚本数据与机密保留。", "success");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SetMessage($"删除失败：{ex.Message}", "error");
        }
    }

    void ReloadScripts()
    {
        if (_closed)
            return;
        try
        {
            _scripts = _reload().ToList();
            _creating = false;
            _renaming = false;
            _confirmDeleteId = null;
            ScriptRecord? selected = _selectedId is null ? null : FindRecord(_selectedId);
            if (selected is not null)
            {
                _confirmDeleteId = null;
                _editFileName = selected.FileName;
                _editSource = selected.Source;
            }
            else
            {
                ScriptRecord? next = _scripts.FirstOrDefault(record => !record.IsBuiltin) ?? _scripts.FirstOrDefault();
                if (next is not null)
                    LoadEditor(next);
                else
                {
                    _selectedId = null;
                    _editFileName = string.Empty;
                    _editSource = string.Empty;
                }
            }
            SetMessage($"已重新扫描脚本目录，共 {_scripts.Count} 个脚本。", "success");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SetMessage($"重新扫描失败：{ex.Message}", "error");
        }
    }

    void OpenFolder()
    {
        if (_closed || _openFolder is null)
            return;
        try
        {
            string? error = _openFolder();
            if (string.IsNullOrEmpty(error))
                SetMessage(null, "info");
            else
                SetMessage(error, "error");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            SetMessage($"无法打开脚本文件夹：{ex.Message}", "error");
        }
    }

    void SetMessage(string? message, string tone)
    {
        _message.Value = message;
        _messageTone.Value = tone;
        _revision.Value++;
    }
}
