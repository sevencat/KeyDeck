namespace AHK.Runtime;

/// <summary>
/// Fallback keyboard/mouse injection through Win32 <c>SendInput</c>, used when no <see cref="IScriptInputHost"/> is provided.
/// </summary>
internal static unsafe class NativeInput
{
    public static void SendText(string text)
    {
        foreach (char ch in text ?? string.Empty)
            NativeMethods.SendUnicodeChar(ch);
    }

    public static void Send(string keys)
    {
        keys ??= string.Empty;
        var modifiers = new List<ushort>();
        int index = 0;
        while (index < keys.Length)
        {
            char ch = keys[index];
            if (ch is '^' or '!' or '+' or '#')
            {
                modifiers.Add(ModifierVk(ch));
                index++;
                continue;
            }

            if (ch == '{')
            {
                int close = keys.IndexOf('}', index + 1);
                if (close < 0)
                {
                    SendCharWithModifiers(ch, modifiers);
                    modifiers.Clear();
                    index++;
                    continue;
                }

                string token = keys.Substring(index + 1, close - index - 1).Trim();
                index = close + 1;
                SendBracedToken(token, modifiers);
                modifiers.Clear();
                continue;
            }

            SendCharWithModifiers(ch, modifiers);
            modifiers.Clear();
            index++;
        }

        foreach (ushort modifier in modifiers)
            SendVk(modifier, up: true);
    }

    public static void Click(AutomationState state, string button, long? x, long? y, int count)
    {
        if (count < 1)
            count = 1;

        if (x.HasValue && y.HasValue)
        {
            (int screenX, int screenY) = ToScreen(state, x.Value, y.Value);
            NativeMethods.SetCursorPos(screenX, screenY);
        }

        (uint down, uint up, uint data) = button.ToLowerInvariant() switch
        {
            "right" or "r" => (NativeMethods.MOUSEEVENTF_RIGHTDOWN, NativeMethods.MOUSEEVENTF_RIGHTUP, 0u),
            "middle" or "m" => (NativeMethods.MOUSEEVENTF_MIDDLEDOWN, NativeMethods.MOUSEEVENTF_MIDDLEUP, 0u),
            "x1" => (NativeMethods.MOUSEEVENTF_XDOWN, NativeMethods.MOUSEEVENTF_XUP, NativeMethods.XBUTTON1),
            "x2" => (NativeMethods.MOUSEEVENTF_XDOWN, NativeMethods.MOUSEEVENTF_XUP, NativeMethods.XBUTTON2),
            _ => (NativeMethods.MOUSEEVENTF_LEFTDOWN, NativeMethods.MOUSEEVENTF_LEFTUP, 0u),
        };

        for (int i = 0; i < count; i++)
        {
            NativeMethods.SendMouse(down, data);
            NativeMethods.SendMouse(up, data);
        }
    }

    public static void MouseMove(AutomationState state, long x, long y, int speedMs, bool relative)
    {
        int screenX;
        int screenY;

        if (relative)
        {
            NativeMethods.POINT current;
            NativeMethods.GetCursorPos(&current);
            screenX = current.X + (int)x;
            screenY = current.Y + (int)y;
        }
        else
        {
            (screenX, screenY) = ToScreen(state, x, y);
        }

        NativeMethods.SetCursorPos(screenX, screenY);
        if (speedMs > 0)
        {
            Thread.Sleep(Math.Min(speedMs, 5000));
        }
    }

    public static void MouseClickDrag(
        AutomationState state,
        string button,
        long x1,
        long y1,
        long x2,
        long y2,
        int speed,
        bool relative)
    {
        int startX;
        int startY;
        int endX;
        int endY;

        if (relative)
        {
            NativeMethods.POINT current;
            NativeMethods.GetCursorPos(&current);
            startX = current.X + (int)x1;
            startY = current.Y + (int)y1;
            endX = current.X + (int)x2;
            endY = current.Y + (int)y2;
        }
        else
        {
            (startX, startY) = ToScreen(state, x1, y1);
            (endX, endY) = ToScreen(state, x2, y2);
        }

        (uint down, uint up) = button.ToLowerInvariant() switch
        {
            "right" or "r" => (NativeMethods.MOUSEEVENTF_RIGHTDOWN, NativeMethods.MOUSEEVENTF_RIGHTUP),
            "middle" or "m" => (NativeMethods.MOUSEEVENTF_MIDDLEDOWN, NativeMethods.MOUSEEVENTF_MIDDLEUP),
            _ => (NativeMethods.MOUSEEVENTF_LEFTDOWN, NativeMethods.MOUSEEVENTF_LEFTUP),
        };

        NativeMethods.SetCursorPos(startX, startY);
        NativeMethods.SendMouse(down);

        int steps = 8;
        int pauseMs = speed > 0 ? Math.Min(speed, 50) : 0;
        for (int step = 1; step <= steps; step++)
        {
            int currentX = startX + (endX - startX) * step / steps;
            int currentY = startY + (endY - startY) * step / steps;
            NativeMethods.SetCursorPos(currentX, currentY);
            if (pauseMs > 0 && step < steps)
                Thread.Sleep(pauseMs);
        }

        NativeMethods.SendMouse(up);
    }

    static (int X, int Y) ToScreen(AutomationState state, long x, long y)
    {
        string mode = state.GetCoordMode("mouse");
        if (mode is "Client" or "Window")
        {
            IntPtr active = NativeMethods.GetForegroundWindow();
            if (active != IntPtr.Zero)
            {
                if (mode == "Client")
                {
                    NativeMethods.POINT point = new() { X = (int)x, Y = (int)y };
                    if (NativeMethods.ClientToScreen(active, &point))
                        return (point.X, point.Y);
                }
                else if (NativeMethods.TryGetWindowRect(active, out NativeMethods.RECT rect))
                {
                    return (rect.Left + (int)x, rect.Top + (int)y);
                }
            }
        }
        return ((int)x, (int)y);
    }

    static ushort ModifierVk(char prefix) => prefix switch
    {
        '^' => 0x11, // Ctrl
        '!' => 0x12, // Alt
        '+' => 0x10, // Shift
        '#' => 0x5B, // LWin
        _ => 0,
    };

    static void SendVk(ushort vk, bool up, bool extended = false)
    {
        if (vk == 0)
            return;

        NativeMethods.INPUT input = default;
        input.type = NativeMethods.INPUT_KEYBOARD;
        input.U.ki.wVk = vk;
        input.U.ki.dwFlags = (up ? NativeMethods.KEYEVENTF_KEYUP : 0u) | (extended ? NativeMethods.KEYEVENTF_EXTENDEDKEY : 0u);
        NativeMethods.SendInputs(&input, 1);
    }

    static void SendCharWithModifiers(char ch, List<ushort> modifiers)
    {
        foreach (ushort modifier in modifiers)
            SendVk(modifier, up: false);

        if (modifiers.Count > 0 && ch < 128 && char.IsLetterOrDigit(ch))
        {
            SendVk((ushort)char.ToUpperInvariant(ch), up: false);
            SendVk((ushort)char.ToUpperInvariant(ch), up: true);
        }
        else
        {
            NativeMethods.SendUnicodeChar(ch);
        }

        for (int i = modifiers.Count - 1; i >= 0; i--)
            SendVk(modifiers[i], up: true);
    }

    static void SendBracedToken(string token, List<ushort> modifiers)
    {
        if (token.Length == 0)
            return;

        string[] parts = token.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string name = parts.Length > 0 ? parts[0] : string.Empty;
        string state = parts.Length > 1 ? parts[1].ToLowerInvariant() : string.Empty;
        if (name.Length == 0)
            return;

        if (TryGetVirtualKey(name, out ushort vk, out bool extended))
        {
            if (state == "down")
            {
                SendVk(vk, up: false, extended);
                return;
            }
            if (state == "up")
            {
                SendVk(vk, up: true, extended);
                return;
            }

            foreach (ushort modifier in modifiers)
                SendVk(modifier, up: false);
            SendVk(vk, up: false, extended);
            SendVk(vk, up: true, extended);
            for (int i = modifiers.Count - 1; i >= 0; i--)
                SendVk(modifiers[i], up: true);
            return;
        }

        if (name.Length == 1)
            SendCharWithModifiers(name[0], modifiers);
    }

    static bool TryGetVirtualKey(string name, out ushort vk, out bool extended)
    {
        extended = false;
        switch (name.ToLowerInvariant())
        {
            case "enter":
            case "return":
                vk = 0x0D;
                return true;
            case "tab":
                vk = 0x09;
                return true;
            case "esc":
            case "escape":
                vk = 0x1B;
                return true;
            case "space":
                vk = 0x20;
                return true;
            case "backspace":
            case "bs":
                vk = 0x08;
                return true;
            case "delete":
            case "del":
                vk = 0x2E;
                extended = true;
                return true;
            case "insert":
            case "ins":
                vk = 0x2D;
                extended = true;
                return true;
            case "up":
                vk = 0x26;
                extended = true;
                return true;
            case "down":
                vk = 0x28;
                extended = true;
                return true;
            case "left":
                vk = 0x25;
                extended = true;
                return true;
            case "right":
                vk = 0x27;
                extended = true;
                return true;
            case "home":
                vk = 0x24;
                extended = true;
                return true;
            case "end":
                vk = 0x23;
                extended = true;
                return true;
            case "pgup":
                vk = 0x21;
                extended = true;
                return true;
            case "pgdn":
                vk = 0x22;
                extended = true;
                return true;
            case "ctrl":
            case "control":
                vk = 0x11;
                return true;
            case "shift":
                vk = 0x10;
                return true;
            case "alt":
                vk = 0x12;
                return true;
            case "lwin":
            case "win":
                vk = 0x5B;
                return true;
            case "rwin":
                vk = 0x5C;
                return true;
            case "capslock":
                vk = 0x14;
                return true;
            case "printscreen":
                vk = 0x2C;
                extended = true;
                return true;
            case "sleep":
                vk = 0x5F;
                return true;
        }

        if (name.Length >= 2 && name[0] is 'f' or 'F' &&
            int.TryParse(name.AsSpan(1), out int functionKey) && functionKey is >= 1 and <= 24)
        {
            vk = (ushort)(0x6F + functionKey);
            return true;
        }

        if (name.Length == 7 &&
            name.StartsWith("numpad", StringComparison.OrdinalIgnoreCase) &&
            name[6] is >= '0' and <= '9')
        {
            vk = (ushort)(0x60 + (name[6] - '0'));
            return true;
        }

        vk = 0;
        return false;
    }
}
