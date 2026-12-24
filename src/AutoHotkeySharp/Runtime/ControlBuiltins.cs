using System.Globalization;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// P1 control builtins: read/write text, query position and click controls addressed by
/// ClassNN (e.g. <c>Edit1</c>, <c>Button2</c>) or <c>ahk_id</c> / raw HWND.
/// </summary>
internal static unsafe class ControlBuiltins
{
    public static void Register(BuiltinFunctionRegistry registry)
    {
        registry.Register("ControlGetText", (context, args) =>
        {
            IntPtr control = ResolveWindowControl(context, args, controlIndex: 0, winTitleIndex: 1);
            return GetControlText(control);
        }, 1, 5);

        registry.Register("ControlSetText", (context, args) =>
        {
            string text = AhkValueOps.ToStringValue(args[0]);
            IntPtr control = ResolveWindowControl(context, args, controlIndex: 1, winTitleIndex: 2);
            NativeMethods.SendMessageStringW(control, NativeMethods.WM_SETTEXT, IntPtr.Zero, text);
            return string.Empty;
        }, 2, 6);

        registry.Register("ControlGetPos", (context, args) =>
        {
            IntPtr control = ResolveWindowControl(context, args, controlIndex: 0, winTitleIndex: 1, out IntPtr window);
            if (!NativeMethods.TryGetWindowRect(control, out NativeMethods.RECT rect))
                throw new AhkException("Failed to retrieve the control position.");

            var points = stackalloc NativeMethods.POINT[2];
            points[0].X = rect.Left;
            points[0].Y = rect.Top;
            points[1].X = rect.Right;
            points[1].Y = rect.Bottom;
            NativeMethods.MapWindowPoints(IntPtr.Zero, window, points, 2);

            var result = new AhkArray();
            result.Push((long)points[0].X);
            result.Push((long)points[0].Y);
            result.Push((long)(points[1].X - points[0].X));
            result.Push((long)(points[1].Y - points[0].Y));
            return result;
        }, 1, 4);

        registry.Register("ControlClick", (context, args) =>
        {
            IntPtr control = ResolveWindowControl(context, args, controlIndex: 0, winTitleIndex: 1);
            string button = AutomationBuiltins.GetOptionalStringArg(args, 3) ?? "Left";
            int count = args.Length >= 5 && args[4] is not null && !(args[4] is string blank && string.IsNullOrWhiteSpace(blank))
                ? (int)AhkValueOps.ToInteger(args[4])
                : 1;
            if (count < 1)
                count = 1;

            bool isButton = NativeMethods.GetWindowClassName(control).StartsWith("Button", StringComparison.OrdinalIgnoreCase);
            string normalizedButton = NormalizeButton(button);
            for (int i = 0; i < count; i++)
            {
                if (isButton && normalizedButton == "Left")
                {
                    NativeMethods.SendMessageW(control, NativeMethods.BM_CLICK, IntPtr.Zero, IntPtr.Zero);
                    continue;
                }

                NativeMethods.RECT client;
                if (!NativeMethods.GetClientRect(control, &client))
                    continue;
                int x = client.Width / 2;
                int y = client.Height / 2;
                IntPtr lParam = (IntPtr)((y << 16) | (x & 0xFFFF));
                (uint down, uint up, int keyState) = normalizedButton switch
                {
                    "Right" => (NativeMethods.WM_RBUTTONDOWN, NativeMethods.WM_RBUTTONUP, NativeMethods.MK_RBUTTON),
                    "Middle" => (NativeMethods.WM_MBUTTONDOWN, NativeMethods.WM_MBUTTONUP, NativeMethods.MK_MBUTTON),
                    _ => (NativeMethods.WM_LBUTTONDOWN, NativeMethods.WM_LBUTTONUP, NativeMethods.MK_LBUTTON),
                };
                NativeMethods.SendMessageW(control, NativeMethods.WM_MOUSEMOVE, IntPtr.Zero, lParam);
                NativeMethods.SendMessageW(control, down, (IntPtr)keyState, lParam);
                NativeMethods.SendMessageW(control, up, IntPtr.Zero, lParam);
            }
            return string.Empty;
        }, 0, 8);
    }

    static IntPtr ResolveWindowControl(ScriptRuntimeContext context, object?[] args, int controlIndex, int winTitleIndex) =>
        ResolveWindowControl(context, args, controlIndex, winTitleIndex, out _);

    static IntPtr ResolveWindowControl(
        ScriptRuntimeContext context,
        object?[] args,
        int controlIndex,
        int winTitleIndex,
        out IntPtr window)
    {
        AutomationState state = context.Interpreter.Automation;
        window = WindowAutomation.ResolveTarget(state, WindowAutomation.GetWinTitleArg(args, winTitleIndex));
        string controlName = controlIndex < args.Length
            ? AutomationBuiltins.GetOptionalStringArg(args, controlIndex) ?? string.Empty
            : string.Empty;
        return ResolveControl(window, controlName);
    }

    static IntPtr ResolveControl(IntPtr window, string controlName)
    {
        string control = controlName.Trim();
        if (control.Length == 0)
            return window;

        if (control.StartsWith("ahk_id ", StringComparison.OrdinalIgnoreCase))
        {
            if (WindowAutomation.TryParseHwndToken(control[7..].Trim(), out IntPtr explicitHandle) &&
                NativeMethods.IsWindow(explicitHandle))
            {
                return explicitHandle;
            }
            throw new AhkException($"Control not found: \"{controlName}\".");
        }

        bool hex = control.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        if ((hex || IsAllDigits(control)) &&
            WindowAutomation.TryParseHwndToken(control, out IntPtr rawHandle) &&
            NativeMethods.IsWindow(rawHandle))
        {
            return rawHandle;
        }

        int digitStart = control.Length;
        while (digitStart > 0 && char.IsAsciiDigit(control[digitStart - 1]))
            digitStart--;
        string className = control[..digitStart];
        if (className.Length == 0)
            throw new AhkException($"Control not found: \"{controlName}\".");
        int instance = 1;
        if (digitStart < control.Length)
        {
            if (!int.TryParse(control.AsSpan(digitStart), NumberStyles.Integer, CultureInfo.InvariantCulture, out instance) || instance < 1)
                throw new AhkException($"Invalid control name: \"{controlName}\".");
        }

        IntPtr child = IntPtr.Zero;
        int seen = 0;
        while (true)
        {
            child = NativeMethods.FindWindowExW(window, child, null, null);
            if (child == IntPtr.Zero)
                break;
            if (NativeMethods.GetWindowClassName(child).Equals(className, StringComparison.OrdinalIgnoreCase))
            {
                seen++;
                if (seen == instance)
                    return child;
            }
        }
        throw new AhkException($"Control not found: \"{controlName}\".");
    }

    static string GetControlText(IntPtr control)
    {
        int length = (int)NativeMethods.SendMessageW(control, NativeMethods.WM_GETTEXTLENGTH, IntPtr.Zero, IntPtr.Zero);
        if (length <= 0)
            return NativeMethods.GetWindowTitle(control);

        char[] buffer = new char[length + 1];
        fixed (char* pointer = buffer)
        {
            int copied = (int)NativeMethods.SendMessageW(
                control,
                NativeMethods.WM_GETTEXT,
                new IntPtr(length + 1),
                (IntPtr)pointer);
            if (copied <= 0)
                return NativeMethods.GetWindowTitle(control);
            return new string(buffer, 0, Math.Min(copied, length));
        }
    }

    static string NormalizeButton(string button)
    {
        string value = (button ?? string.Empty).Trim().ToLowerInvariant();
        if (value.StartsWith("r", StringComparison.Ordinal))
            return "Right";
        if (value.StartsWith("m", StringComparison.Ordinal))
            return "Middle";
        return "Left";
    }

    static bool IsAllDigits(string text)
    {
        foreach (char ch in text)
        {
            if (ch is < '0' or > '9')
                return false;
        }
        return text.Length > 0;
    }
}
