using Microsoft.Win32;

namespace Kemigo.App;

/// <summary>Mở cùng Windows cho riêng tài khoản này. Mặc định tắt; người dùng tự bật.</summary>
internal static class AutoStart
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Kemigo";

    public static bool Enabled
    {
        get { using var key = Registry.CurrentUser.OpenSubKey(Key); return key?.GetValue(Name) is not null; }
    }

    public static void Toggle()
    {
        if (Enabled) { using var key = Registry.CurrentUser.OpenSubKey(Key, writable: true); key?.DeleteValue(Name, throwOnMissingValue: false); }
        else Write();
    }

    /// <summary>File .exe có thể đã được chuyển sang thư mục khác.</summary>
    public static void Refresh() { if (Enabled) Write(); }

    private static void Write()
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        key.SetValue(Name, $"\"{Environment.ProcessPath}\"");
    }
}
