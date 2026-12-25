using System.Globalization;
using AHK.Values;

namespace AHK.Runtime;

/// <summary>
/// P1 input/clipboard/notification builtins: SendInput/SendPlay aliases, key/mouse delays,
/// mouse drag, clipboard wait, tray tip, beep and InputBox.
/// </summary>
internal static class P1InputBuiltins
{
    public static void Register(BuiltinFunctionRegistry registry)
    {
        registry.Register("SendInput", (context, args) => SendLike(context, args), 1, 2);
        registry.Register("SendPlay", (context, args) => SendLike(context, args), 1, 2);

        registry.Register("SetKeyDelay", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            long previous = state.KeyDelay;
            long delay = args.Length >= 1 && args[0] is not null && !(args[0] is string blank && string.IsNullOrWhiteSpace(blank))
                ? AhkValueOps.ToInteger(args[0])
                : 10;
            long pressDuration = args.Length >= 2 && args[1] is not null && !(args[1] is string blank2 && string.IsNullOrWhiteSpace(blank2))
                ? AhkValueOps.ToInteger(args[1])
                : state.KeyPressDuration;
            state.KeyDelay = (int)Math.Clamp(delay, -1, 10_000);
            state.KeyPressDuration = (int)Math.Clamp(pressDuration, -1, 10_000);
            return previous;
        }, 0, 3);

        registry.Register("SetMouseDelay", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            long previous = state.MouseDelay;
            long delay = args.Length >= 1 && args[0] is not null && !(args[0] is string blank && string.IsNullOrWhiteSpace(blank))
                ? AhkValueOps.ToInteger(args[0])
                : 10;
            state.MouseDelay = (int)Math.Clamp(delay, -1, 10_000);
            return previous;
        }, 0, 2);

        registry.Register("MouseClickDrag", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            string button = NormalizeButton(AutomationBuiltins.GetOptionalStringArg(args, 0) ?? "Left");
            long x1 = AhkValueOps.ToInteger(args[1]);
            long y1 = AhkValueOps.ToInteger(args[2]);
            long x2 = AhkValueOps.ToInteger(args[3]);
            long y2 = AhkValueOps.ToInteger(args[4]);
            int speed = 2;
            if (args.Length >= 6 && args[5] is not null && !(args[5] is string blank && string.IsNullOrWhiteSpace(blank)))
                speed = (int)AhkValueOps.ToInteger(args[5]);
            bool relative = false;
            if (args.Length >= 7 && args[6] is not null)
            {
                string flag = AhkValueOps.ToStringValue(args[6]).Trim();
                relative = flag.StartsWith("R", StringComparison.OrdinalIgnoreCase);
            }

            IScriptInputHost? input = context.Options.Input;
            if (input is not null)
                input.MouseClickDrag(button, x1, y1, x2, y2, speed, relative);
            else
                NativeInput.MouseClickDrag(state, button, x1, y1, x2, y2, speed, relative);
            return string.Empty;
        }, 5, 7);

        registry.Register("ClipWait", (context, args) =>
        {
            AutomationState state = context.Interpreter.Automation;
            double timeout = 0.5;
            if (args.Length >= 1 && args[0] is not null && !(args[0] is string blank && string.IsNullOrWhiteSpace(blank)))
                timeout = AhkValueOps.ToDouble(args[0]);
            if (timeout < 0)
                timeout = 0;

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                if (state.GetClipboard().Length > 0)
                    return 1L;

                double remaining = timeout - stopwatch.Elapsed.TotalSeconds;
                if (remaining <= 0)
                    return 0L;

                int delayMs = (int)Math.Clamp(remaining * 1000, 1, 20);
                if (context.CancellationToken.WaitHandle.WaitOne(delayMs))
                    context.CancellationToken.ThrowIfCancellationRequested();
            }
        }, 0, 2);

        registry.Register("TrayTip", (context, args) =>
        {
            string text = AutomationBuiltins.GetOptionalStringArg(args, 0) ?? string.Empty;
            string? title = AutomationBuiltins.GetOptionalStringArg(args, 1);
            double timeout = 3;
            if (args.Length >= 4 && args[3] is not null && !(args[3] is string blank && string.IsNullOrWhiteSpace(blank)))
                timeout = AhkValueOps.ToDouble(args[3]);
            int durationMs = timeout > 0 ? (int)Math.Min(timeout * 1000, int.MaxValue) : 3000;

            string display = string.IsNullOrEmpty(text) || string.IsNullOrWhiteSpace(title)
                ? text
                : title + "\n" + text;
            context.Options.Ui?.ShowToolTip(new ScriptToolTipRequest
            {
                Text = display,
                DurationMs = durationMs,
            });
            return string.Empty;
        }, 0, 4);

        registry.Register("SoundBeep", (_, args) =>
        {
            uint frequency = 523;
            uint duration = 150;
            if (args.Length >= 1 && args[0] is not null && !(args[0] is string blank && string.IsNullOrWhiteSpace(blank)))
                frequency = (uint)Math.Clamp(AhkValueOps.ToInteger(args[0]), 37, 32767);
            if (args.Length >= 2 && args[1] is not null && !(args[1] is string blank2 && string.IsNullOrWhiteSpace(blank2)))
                duration = (uint)Math.Clamp(AhkValueOps.ToInteger(args[1]), 1, 60_000);
            NativeMethods.Beep(frequency, duration);
            return string.Empty;
        }, 0, 2);

        registry.Register("InputBox", (context, args) =>
        {
            string prompt = AutomationBuiltins.GetOptionalStringArg(args, 0) ?? string.Empty;
            string? title = AutomationBuiltins.GetOptionalStringArg(args, 1);
            string? options = AutomationBuiltins.GetOptionalStringArg(args, 2);
            string? defaultValue = AutomationBuiltins.GetOptionalStringArg(args, 3);
            IScriptUiHost? ui = context.Options.Ui;
            string? value = ui?.ShowInputBox(new ScriptInputBoxRequest
            {
                Prompt = prompt,
                Title = title,
                Options = options,
                DefaultValue = defaultValue,
            });
            var result = new AhkObject();
            result.SetProperty("Result", ui is not null && value is not null ? "OK" : "Cancel");
            result.SetProperty("Value", value ?? string.Empty);
            return result;
        }, 0, 4);
    }

    static object SendLike(ScriptRuntimeContext context, object?[] args)
    {
        string keys = AhkValueOps.ToStringValue(args[0]);
        IScriptInputHost? input = context.Options.Input;
        if (input is not null)
            input.Send(keys);
        else
            NativeInput.Send(keys);
        return string.Empty;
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
}
