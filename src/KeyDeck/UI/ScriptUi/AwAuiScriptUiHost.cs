using System.Runtime.ExceptionServices;
using AHK;
using AwAUI.Threading;
using AwAUI.UI;

namespace KeyDeck.UI.ScriptUi;

/// <summary>
/// Script interaction host backed by AwAUI. Scripts normally run on a background thread, so
/// every UI request is posted to the AwAUI dispatcher and the script thread waits for the
/// dialog/picker result.
/// </summary>
public sealed class AwAuiScriptUiHost : IScriptUiHost, IScriptGuiHost, IDisposable
{
    readonly IDispatcher? _dispatcher;
    readonly IScriptDialogPresenter _presenter;
    readonly IScriptGuiPresenter? _guiPresenter;

    public AwAuiScriptUiHost(IDispatcher? dispatcher, Func<Window?> ownerProvider, AwAUI.Graphics.Bitmap? appIcon = null)
        : this(dispatcher, new ScriptDialogs(dispatcher, ownerProvider, appIcon), new ScriptGuiWindows(appIcon))
    {
    }

    public AwAuiScriptUiHost(IDispatcher? dispatcher, IScriptDialogPresenter presenter)
        : this(dispatcher, presenter, guiPresenter: null)
    {
    }

    public AwAuiScriptUiHost(IDispatcher? dispatcher, IScriptDialogPresenter presenter, IScriptGuiPresenter? guiPresenter)
    {
        _dispatcher = dispatcher;
        _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
        _guiPresenter = guiPresenter;
    }

    /// <summary>Host control factory registry when the AwAUI GUI presenter is used; null otherwise.</summary>
    public ScriptUiControlFactoryRegistry? ControlFactories =>
        (_guiPresenter as ScriptGuiWindows)?.ControlFactories;

    public string ShowMessageBox(ScriptMessageBoxRequest request) =>
        RunOnUi(() => _presenter.ShowMessageBoxAsync(request));

    public string? ShowInputBox(ScriptInputBoxRequest request) =>
        RunOnUi(() => _presenter.ShowInputBoxAsync(request));

    public IReadOnlyList<string> ShowFileSelect(ScriptFileSelectRequest request) =>
        RunOnUi(() => _presenter.ShowFileSelectAsync(request));

    public string? ShowFolderSelect(ScriptFolderSelectRequest request) =>
        RunOnUi(() => _presenter.ShowFolderSelectAsync(request));

    public void ShowToolTip(ScriptToolTipRequest request)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
        {
            PostToolTip(request);
            return;
        }

        _dispatcher.Post(() => PostToolTip(request));
    }

    public void ShowWindow(ScriptUiWindowModel window, Action<ScriptUiEvent> postEvent)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(postEvent);
        RunOnUi(() => GuiPresenter.ShowWindow(window, postEvent));
    }

    public void UpdateWindow(ScriptUiWindowModel window)
    {
        ArgumentNullException.ThrowIfNull(window);
        RunOnUi(() => GuiPresenter.UpdateWindow(window));
    }

    public void HideWindow(string windowId) =>
        RunOnUi(() => GuiPresenter.HideWindow(windowId));

    public void CloseWindow(string windowId) =>
        RunOnUi(() => GuiPresenter.CloseWindow(windowId));

    public void ShowMenu(ScriptUiMenuModel menu, int x, int y, Action<ScriptUiEvent> postEvent)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(postEvent);
        RunOnUi(() => GuiPresenter.ShowMenu(menu, x, y, postEvent));
    }

    public void CloseMenu(string menuId) =>
        RunOnUi(() => GuiPresenter.CloseMenu(menuId));

    public void Dispose()
    {
        if (_guiPresenter is IDisposable guiDisposable)
            guiDisposable.Dispose();
        if (_presenter is IDisposable disposable)
            disposable.Dispose();
    }

    IScriptGuiPresenter GuiPresenter =>
        _guiPresenter ?? throw new InvalidOperationException("Script GUI presenter is not configured.");

    void RunOnUi(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
        {
            action();
            return;
        }

        using var completed = new ManualResetEventSlim(false);
        ExceptionDispatchInfo? error = null;
        _dispatcher.Post(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                error = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                completed.Set();
            }
        });

        completed.Wait();
        error?.Throw();
    }

    void PostToolTip(ScriptToolTipRequest request)
    {
        try
        {
            _presenter.ShowToolTip(request);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Tool tips are best-effort: a failed popup must not crash the UI thread.
        }
    }

    T RunOnUi<T>(Func<Task<T>> operation)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
            return operation().GetAwaiter().GetResult();

        using var completed = new ManualResetEventSlim(false);
        T result = default!;
        ExceptionDispatchInfo? error = null;
        _dispatcher.Post(async () =>
        {
            try
            {
                result = await operation().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                error = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                completed.Set();
            }
        });

        completed.Wait();
        error?.Throw();
        return result;
    }
}
