using System.Runtime.InteropServices;

namespace Kemigo.App;

internal static class Native
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    public const uint SWP_NOACTIVATE = 0x10;
    public static readonly nint HWND_TOPMOST = -1;

    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindow(string className, string? title);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint hwnd, out int pid);
    [DllImport("user32.dll")] public static extern int GetWindowLong(nint hwnd, int index);
    [DllImport("user32.dll")] public static extern int SetWindowLong(nint hwnd, int index, int value);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    public const int WM_HOTKEY = 0x312;
    public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(nint icon);
    [DllImport("ole32.dll", CharSet = CharSet.Unicode)] private static extern int CLSIDFromProgID(string progId, out Guid clsid);
    [DllImport("oleaut32.dll")] private static extern int GetActiveObject(in Guid clsid, nint reserved, [MarshalAs(UnmanagedType.IUnknown)] out object? obj);

    public static void AddExStyle(nint hwnd, int style) => SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | style);

    /// <summary>.NET hiện đại không còn Marshal.GetActiveObject nên gọi thẳng Windows.</summary>
    public static object? GetRunningExcel() =>
        CLSIDFromProgID("Excel.Application", out var id) == 0 && GetActiveObject(id, 0, out var obj) == 0 ? obj : null;
}
