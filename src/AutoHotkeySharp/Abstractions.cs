namespace AHK;

public sealed class ScriptMessageBoxRequest
{
    public string Text { get; init; } = string.Empty;

    public string? Title { get; init; }

    public string? Options { get; init; }

    public int? TimeoutSeconds { get; init; }
}

public sealed class ScriptInputBoxRequest
{
    public string Prompt { get; init; } = string.Empty;

    public string? Title { get; init; }

    public string? DefaultValue { get; init; }

    public string? Options { get; init; }
}

public sealed class ScriptFileSelectRequest
{
    public string? Title { get; init; }

    public string? Filter { get; init; }

    public string? DefaultDirectory { get; init; }

    public bool Multiple { get; init; }

    public bool Save { get; init; }
}

public sealed class ScriptFolderSelectRequest
{
    public string? Title { get; init; }

    public string? DefaultDirectory { get; init; }
}

public sealed class ScriptToolTipRequest
{
    public string Text { get; init; } = string.Empty;

    public int X { get; init; }

    public int Y { get; init; }

    public int DurationMs { get; init; }

    public int Id { get; init; }
}

public interface IScriptUiHost
{
    string ShowMessageBox(ScriptMessageBoxRequest request);

    string? ShowInputBox(ScriptInputBoxRequest request);

    IReadOnlyList<string> ShowFileSelect(ScriptFileSelectRequest request);

    string? ShowFolderSelect(ScriptFolderSelectRequest request);

    void ShowToolTip(ScriptToolTipRequest request);
}

public interface IScriptDataStore
{
    string? Read(string scriptId, string key);

    void Write(string scriptId, string key, string jsonValue);

    bool Delete(string scriptId, string key);
}

public interface ISecretStore
{
    string? Read(string ownerType, string ownerId, string name);

    void Write(string ownerType, string ownerId, string name, string value);

    bool Delete(string ownerType, string ownerId, string name);
}

/// <summary>Optional keyboard/mouse input host; when omitted, Win32 SendInput is used.</summary>
public interface IScriptInputHost
{
    void SendText(string text);

    void Send(string keys);

    void Click(string button, long? x, long? y, int count);

    void MouseMove(long x, long y, int speedMs, bool relative);

    void SetCoordMode(string targetType, string relativeTo);

    /// <summary>
    /// Drags with <paramref name="button"/> held from (x1, y1) to (x2, y2). Hosts that do not
    /// implement dragging fall back to moving to the start point and clicking there.
    /// </summary>
    void MouseClickDrag(string button, long x1, long y1, long x2, long y2, int speedMs, bool relative)
    {
        MouseMove(x1, y1, 0, relative);
        Click(button, null, null, 1);
    }
}
