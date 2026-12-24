using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// Window-related P0 builtins. <c>WinGetPos</c> is simplified to return a 1-based array
/// <c>[x, y, width, height]</c> because this interpreter subset has no ByRef parameters.
/// Other window functions accept <c>WinTitle</c> plus optional WinText/Exclude parameters,
/// which are accepted for signature compatibility but ignored.
/// </summary>
internal static class WindowAutomation
{
    sealed class WindowCriteria
    {
        public string? Title;
        public string? ClassName;
        public string? Exe;
        public long? Pid;
        public IntPtr? Id;
    }

    public static void Register(BuiltinFunctionRegistry registry)
    {
        registry.Register("WinExist", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            return FindExisting(state, GetWinTitleArg(args, 0)).ToInt64();
        }, 0, 4);

        registry.Register("WinActive", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            return FindActive(state, GetWinTitleArg(args, 0)).ToInt64();
        }, 0, 4);

        registry.Register("WinActivate", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            IntPtr hwnd = ResolveTarget(state, GetWinTitleArg(args, 0));
            Activate(hwnd);
            return string.Empty;
        }, 0, 4);

        registry.Register("WinWait", (context, args) => WaitForWindow(context, args, activeOnly: false), 0, 5);

        registry.Register("WinWaitActive", (context, args) => WaitForWindow(context, args, activeOnly: true), 0, 5);

        registry.Register("WinClose", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            IntPtr hwnd = ResolveTarget(state, GetWinTitleArg(args, 0));
            NativeMethods.PostMessageW(hwnd, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            state.CaptureLastError();

            double? waitSeconds = TryGetOptionalDouble(args, 2);
            if (waitSeconds is double seconds && seconds > 0)
                WaitWhileWindowExists(context, hwnd, seconds);
            return string.Empty;
        }, 0, 5);

        registry.Register("WinMinimize", (context, args) => ShowWindowCommand(context, args, NativeMethods.SW_MINIMIZE), 0, 4);
        registry.Register("WinMaximize", (context, args) => ShowWindowCommand(context, args, NativeMethods.SW_MAXIMIZE), 0, 4);
        registry.Register("WinRestore", (context, args) => ShowWindowCommand(context, args, NativeMethods.SW_RESTORE), 0, 4);

        // WinMove(X?, Y?, Width?, Height?, WinTitle?, WinText?, ExcludeTitle?, ExcludeText?)
        registry.Register("WinMove", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            bool hasX = TryGetOptionalInteger(args, 0, out long x);
            bool hasY = TryGetOptionalInteger(args, 1, out long y);
            bool hasWidth = TryGetOptionalInteger(args, 2, out long width);
            bool hasHeight = TryGetOptionalInteger(args, 3, out long height);
            IntPtr hwnd = ResolveTarget(state, GetWinTitleArg(args, 4));
            if (!hasX && !hasY && !hasWidth && !hasHeight)
                return string.Empty;

            if (!NativeMethods.TryGetWindowRect(hwnd, out NativeMethods.RECT rect))
                throw new AhkException("Failed to retrieve the window position.");

            int newX = hasX ? (int)x : rect.Left;
            int newY = hasY ? (int)y : rect.Top;
            int newWidth = hasWidth ? (int)width : rect.Width;
            int newHeight = hasHeight ? (int)height : rect.Height;

            uint flags = NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE;
            if (!NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, newX, newY, newWidth, newHeight, flags))
            {
                state.CaptureLastError();
                throw new AhkException($"Failed to move the window (error {state.LastError}).");
            }
            return string.Empty;
        }, 0, 8);

        registry.Register("WinGetPos", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            IntPtr hwnd = ResolveTarget(state, GetWinTitleArg(args, 0));
            if (!NativeMethods.TryGetWindowRect(hwnd, out NativeMethods.RECT rect))
                throw new AhkException("Failed to retrieve the window position.");

            var result = new AhkArray();
            result.Push((long)rect.Left);
            result.Push((long)rect.Top);
            result.Push((long)rect.Width);
            result.Push((long)rect.Height);
            return result;
        }, 0, 4);

        registry.Register("WinGetTitle", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            IntPtr hwnd = ResolveTarget(state, GetWinTitleArg(args, 0));
            return NativeMethods.GetWindowTitle(hwnd);
        }, 0, 4);

        registry.Register("WinGetClass", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            IntPtr hwnd = ResolveTarget(state, GetWinTitleArg(args, 0));
            return NativeMethods.GetWindowClassName(hwnd);
        }, 0, 4);

        registry.Register("SetTitleMatchMode", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            object? first = args[0];
            if (args.Length == 1 && first is string text &&
                (text.Trim().Equals("Fast", StringComparison.OrdinalIgnoreCase) ||
                 text.Trim().Equals("Slow", StringComparison.OrdinalIgnoreCase)))
            {
                string speed = text.Trim().Equals("Fast", StringComparison.OrdinalIgnoreCase) ? "Fast" : "Slow";
                return state.SetTitleMatchSpeed(speed);
            }
            return state.SetTitleMatchModeFromValue(first);
        }, 1, 2);
    }

    static object ShowWindowCommand(ScriptRuntimeContext context, object?[] args, int command)
    {
        AutomationState state = context.Interpreter.Automation;
        IntPtr hwnd = ResolveTarget(state, GetWinTitleArg(args, 0));
        NativeMethods.ShowWindow(hwnd, command);
        return string.Empty;
    }

    static object WaitForWindow(ScriptRuntimeContext context, object?[] args, bool activeOnly)
    {
        AutomationState state = context.Interpreter.Automation;
        string? winTitle = GetWinTitleArg(args, 0);
        double? timeout = TryGetOptionalDouble(args, 2);

        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            IntPtr found = activeOnly ? FindActive(state, winTitle) : FindExisting(state, winTitle);
            if (found != IntPtr.Zero)
                return found.ToInt64();

            int delayMs = 20;
            if (timeout is double seconds)
            {
                double remaining = seconds - stopwatch.Elapsed.TotalSeconds;
                if (remaining <= 0)
                    return 0L;
                delayMs = (int)Math.Clamp(remaining * 1000, 1, 20);
            }

            if (context.CancellationToken.WaitHandle.WaitOne(delayMs))
                context.CancellationToken.ThrowIfCancellationRequested();
        }
    }

    static void WaitWhileWindowExists(ScriptRuntimeContext context, IntPtr hwnd, double seconds)
    {
        var stopwatch = Stopwatch.StartNew();
        while (NativeMethods.IsWindow(hwnd))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (stopwatch.Elapsed.TotalSeconds >= seconds)
                return;
            if (context.CancellationToken.WaitHandle.WaitOne(20))
                context.CancellationToken.ThrowIfCancellationRequested();
        }
    }

    static void Activate(IntPtr hwnd)
    {
        if (NativeMethods.IsIconic(hwnd))
            NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);

        if (NativeMethods.SetForegroundWindow(hwnd))
            return;

        IntPtr foreground = NativeMethods.GetForegroundWindow();
        uint foregroundThread = foreground != IntPtr.Zero ? NativeMethods.GetWindowThreadId(foreground) : 0;
        uint currentThread = NativeMethods.GetCurrentThreadId();
        bool attached = false;
        if (foregroundThread != 0 && foregroundThread != currentThread)
            attached = NativeMethods.AttachThreadInput(currentThread, foregroundThread, true);

        NativeMethods.SetForegroundWindow(hwnd);
        NativeMethods.BringWindowToTop(hwnd);

        if (attached)
            NativeMethods.AttachThreadInput(currentThread, foregroundThread, false);
    }

    internal static IntPtr ResolveTarget(AutomationState state, string? winTitle)
    {
        IntPtr hwnd = FindExisting(state, winTitle);
        if (hwnd == IntPtr.Zero)
            throw new AhkException("Target window not found.");
        return hwnd;
    }

    static IntPtr FindExisting(AutomationState state, string? winTitle)
    {
        if (string.IsNullOrWhiteSpace(winTitle))
            return NativeMethods.IsWindow(state.LastFoundWindow) ? state.LastFoundWindow : IntPtr.Zero;

        string trimmed = winTitle.Trim();
        if (trimmed.Equals("A", StringComparison.OrdinalIgnoreCase))
        {
            IntPtr active = NativeMethods.GetForegroundWindow();
            if (active != IntPtr.Zero)
                state.LastFoundWindow = active;
            return active;
        }

        if (trimmed.IndexOfAny([' ', '\t', '\r', '\n']) < 0 && TryParseHwndToken(trimmed, out IntPtr pureHwnd))
        {
            IntPtr found = NativeMethods.IsWindow(pureHwnd) ? pureHwnd : IntPtr.Zero;
            if (found != IntPtr.Zero)
                state.LastFoundWindow = found;
            return found;
        }

        WindowCriteria criteria = ParseCriteria(trimmed);
        if (criteria.Id is IntPtr explicitId)
        {
            IntPtr found = NativeMethods.IsWindow(explicitId) && MatchesWindow(explicitId, criteria, state)
                ? explicitId
                : IntPtr.Zero;
            if (found != IntPtr.Zero)
                state.LastFoundWindow = found;
            return found;
        }

        for (IntPtr hwnd = NativeMethods.GetTopWindow(IntPtr.Zero);
             hwnd != IntPtr.Zero;
             hwnd = NativeMethods.GetWindow(hwnd, NativeMethods.GW_HWNDNEXT))
        {
            if (MatchesWindow(hwnd, criteria, state))
            {
                state.LastFoundWindow = hwnd;
                return hwnd;
            }
        }
        return IntPtr.Zero;
    }

    static IntPtr FindActive(AutomationState state, string? winTitle)
    {
        IntPtr active = NativeMethods.GetForegroundWindow();
        if (active == IntPtr.Zero)
            return IntPtr.Zero;

        if (string.IsNullOrWhiteSpace(winTitle))
            return state.LastFoundWindow != IntPtr.Zero && active == state.LastFoundWindow ? active : IntPtr.Zero;

        string trimmed = winTitle.Trim();
        if (trimmed.Equals("A", StringComparison.OrdinalIgnoreCase))
        {
            state.LastFoundWindow = active;
            return active;
        }

        if (trimmed.IndexOfAny([' ', '\t', '\r', '\n']) < 0 && TryParseHwndToken(trimmed, out IntPtr pureHwnd))
            return active == pureHwnd ? active : IntPtr.Zero;

        WindowCriteria criteria = ParseCriteria(trimmed);
        if (!MatchesWindow(active, criteria, state))
            return IntPtr.Zero;

        state.LastFoundWindow = active;
        return active;
    }

    static bool MatchesWindow(IntPtr hwnd, WindowCriteria criteria, AutomationState state)
    {
        if (criteria.Id is IntPtr expectedId && hwnd != expectedId)
            return false;

        bool pureHwnd = criteria.Id is not null;
        if (!pureHwnd && !NativeMethods.IsWindowVisible(hwnd))
            return false;

        if (criteria.Title is not null)
        {
            string title = NativeMethods.GetWindowTitle(hwnd);
            if (!state.TitleMatches(title, criteria.Title))
                return false;
        }

        if (criteria.ClassName is not null)
        {
            string className = NativeMethods.GetWindowClassName(hwnd);
            if (!state.TitleMatches(className, criteria.ClassName))
                return false;
        }

        if (criteria.Pid is long pid || criteria.Exe is not null)
        {
            uint actualPid = NativeMethods.GetWindowProcessId(hwnd);
            if (criteria.Pid is long expectedPid && actualPid != (uint)expectedPid)
                return false;

            if (criteria.Exe is not null)
            {
                string exeName = GetProcessName(actualPid);
                if (exeName.Length == 0 || !state.TitleMatches(exeName, criteria.Exe, ignoreCase: true))
                    return false;
            }
        }

        return true;
    }

    static string GetProcessName(uint pid)
    {
        try
        {
            using Process process = Process.GetProcessById((int)pid);
            return process.ProcessName + ".exe";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return string.Empty;
        }
    }

    static WindowCriteria ParseCriteria(string winTitle)
    {
        var criteria = new WindowCriteria();
        var titleParts = new List<string>();
        string[] tokens = winTitle.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            if (i + 1 < tokens.Length && token.Equals("ahk_id", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseHwndToken(tokens[++i], out IntPtr id))
                    criteria.Id = id;
            }
            else if (i + 1 < tokens.Length && token.Equals("ahk_class", StringComparison.OrdinalIgnoreCase))
            {
                criteria.ClassName = tokens[++i];
            }
            else if (i + 1 < tokens.Length && token.Equals("ahk_exe", StringComparison.OrdinalIgnoreCase))
            {
                criteria.Exe = tokens[++i];
            }
            else if (i + 1 < tokens.Length && token.Equals("ahk_pid", StringComparison.OrdinalIgnoreCase))
            {
                if (long.TryParse(tokens[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out long pid))
                    criteria.Pid = pid;
            }
            else
            {
                titleParts.Add(token);
            }
        }

        if (titleParts.Count > 0)
            criteria.Title = string.Join(' ', titleParts);
        return criteria;
    }

    internal static bool TryParseHwndToken(string token, out IntPtr hwnd)
    {
        hwnd = IntPtr.Zero;
        string text = token.Trim();
        if (text.Length == 0)
            return false;

        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (long.TryParse(text[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hex))
            {
                hwnd = (IntPtr)hex;
                return true;
            }
            return false;
        }

        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long value))
        {
            hwnd = (IntPtr)value;
            return true;
        }
        return false;
    }

    internal static string? GetWinTitleArg(object?[] args, int index)
    {
        if (index >= args.Length)
            return null;
        object? value = args[index];
        if (value is null)
            return null;
        if (value is long integer)
            return "ahk_id " + integer.ToString(CultureInfo.InvariantCulture);
        if (value is double floating)
            return "ahk_id " + (long)floating;
        return AhkValueOps.ToStringValue(value);
    }

    static bool TryGetOptionalInteger(object?[] args, int index, out long value)
    {
        value = 0;
        if (index >= args.Length)
            return false;
        object? raw = args[index];
        if (raw is null)
            return false;
        if (raw is string text && string.IsNullOrWhiteSpace(text))
            return false;
        value = AhkValueOps.ToInteger(raw);
        return true;
    }

    static double? TryGetOptionalDouble(object?[] args, int index)
    {
        if (index >= args.Length)
            return null;
        object? raw = args[index];
        if (raw is null)
            return null;
        if (raw is string text && string.IsNullOrWhiteSpace(text))
            return null;
        double value = AhkValueOps.ToDouble(raw);
        return value < 0 ? 0 : value;
    }
}
