using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AutoHotkeySharp.Tests;

/// <summary>
/// Creates a small off-screen "Static" popup window on the test thread so window builtins can be tested
/// against a real, safe and controllable HWND without touching other applications.
/// </summary>
internal static unsafe partial class TestWindow
{
    const uint WS_POPUP = 0x80000000;
    const uint WS_VISIBLE = 0x10000000;
    const uint WS_CHILD = 0x40000000;
    const uint WS_EX_TOOLWINDOW = 0x00000080;
    const uint PM_REMOVE = 0x0001;

    [StructLayout(LayoutKind.Sequential)]
    struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public UIntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CreateWindowExW(
        uint dwExStyle,
        string? lpClassName,
        string? lpWindowName,
        uint dwStyle,
        int x,
        int y,
        int width,
        int height,
        IntPtr hWndParent,
        IntPtr hMenu,
        IntPtr hInstance,
        IntPtr lpParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyWindow(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindow(IntPtr hWnd);

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessageW(MSG* lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TranslateMessage(MSG* lpMsg);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    private static partial IntPtr DispatchMessageW(MSG* lpMsg);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr GetModuleHandleW(string? lpModuleName);

    public static IntPtr Create(string title)
    {
        return CreateWindowExW(
            WS_EX_TOOLWINDOW,
            "STATIC",
            title,
            WS_POPUP | WS_VISIBLE,
            -3200,
            -3200,
            200,
            120,
            IntPtr.Zero,
            IntPtr.Zero,
            GetModuleHandleW(null),
            IntPtr.Zero);
    }

    public static IntPtr CreateChild(IntPtr parent, string className, string text, int x, int y, int width, int height)
    {
        return CreateWindowExW(
            0,
            className,
            text,
            WS_CHILD | WS_VISIBLE,
            x,
            y,
            width,
            height,
            parent,
            IntPtr.Zero,
            GetModuleHandleW(null),
            IntPtr.Zero);
    }

    public static bool PumpUntil(Func<bool> condition, TimeSpan timeout)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed >= timeout)
                return false;
            PumpMessages();
            Thread.Sleep(5);
        }
        return true;
    }

    static void PumpMessages()
    {
        MSG message;
        while (PeekMessageW(&message, IntPtr.Zero, 0, 0, PM_REMOVE))
        {
            TranslateMessage(&message);
            DispatchMessageW(&message);
        }
    }
}
