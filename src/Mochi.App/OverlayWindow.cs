using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Mochi.App;

/// <summary>Khung cam quanh vị trí cần bấm. Chuột xuyên qua khung nên người dùng vẫn bấm được bên dưới.</summary>
internal sealed class OverlayWindow : Window
{
    private const int Margin_ = 5;
    private readonly nint _handle;

    public OverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        IsHitTestVisible = false;
        Content = new Border { BorderBrush = Brushes.OrangeRed, BorderThickness = new(4), CornerRadius = new(6) };

        _handle = new WindowInteropHelper(this).EnsureHandle();
        Native.SetWindowLong(_handle, Native.GWL_EXSTYLE, Native.GetWindowLong(_handle, Native.GWL_EXSTYLE)
            | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
    }

    /// <param name="r">Pixel vật lý, để đúng trên nhiều màn hình khác tỷ lệ.</param>
    public void Point(Rect? r)
    {
        if (r is not { } rect) { Hide(); return; }
        if (!IsVisible) Show();
        Native.SetWindowPos(_handle, Native.HWND_TOPMOST, (int)rect.X - Margin_, (int)rect.Y - Margin_,
            (int)rect.Width + 2 * Margin_, (int)rect.Height + 2 * Margin_, Native.SWP_NOACTIVATE);
    }
}
