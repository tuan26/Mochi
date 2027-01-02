using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Kemigo.App;

/// <summary>Nhân vật nổi trên màn hình: bấm để mở chat, kéo để di chuyển, chuột phải để mở menu.</summary>
internal sealed class CompanionWindow : Window
{
    private const double Large = 110, Mini = 56, DragThreshold = 4;

    private readonly AppSettings _settings;
    private readonly MainWindow _chat;
    private readonly Image _image = new();
    private readonly Forms.NotifyIcon _tray = new();
    private nint _icon;
    private bool _hotkey;

    public CompanionWindow(AppSettings settings, MainWindow chat)
    {
        (_settings, _chat) = (settings, chat);
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        Cursor = Cursors.Hand;
        Content = _image;
        ContextMenu = new ContextMenu();
        ContextMenuOpening += (_, _) => BuildMenu();
        BuildMenu();

        MouseLeftButtonDown += OnPress;
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            Native.AddExStyle(handle, Native.WS_EX_TOOLWINDOW);
            // Có thể thất bại nếu ứng dụng khác đã dùng phím này; khi đó menu không ghi phím tắt.
            _hotkey = Native.RegisterHotKey(handle, 1, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, 'M');
            HwndSource.FromHwnd(handle)!.AddHook(OnMessage);
        };
        // Rút màn hình phụ hay đổi độ phân giải có thể làm nhân vật nằm ngoài vùng nhìn thấy.
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        Closed += (_, _) => { SystemEvents.DisplaySettingsChanged -= OnDisplayChanged; _tray.Dispose(); if (_icon != 0) Native.DestroyIcon(_icon); };

        Resize();
        var area = SystemParameters.WorkArea;
        Left = settings.Left ?? area.Right - Width - 24;
        Top = settings.Top ?? area.Bottom - Height - 24;
        KeepOnScreen();

        _tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Reveal(); };
        _tray.ContextMenuStrip = new Forms.ContextMenuStrip();
        _tray.ContextMenuStrip.Items.Add("Hiện nhân vật", null, (_, _) => Reveal());
        _tray.ContextMenuStrip.Items.Add("Thoát", null, (_, _) => Application.Current.Shutdown());
        ApplyLook();
        _tray.Visible = true;
    }

    public void ToggleChat()
    {
        if (_chat.IsVisible) { _chat.Hide(); return; }
        _chat.ShowBeside(new Rect(Left, Top, Width, Height));
    }

    private nint OnMessage(nint window, int message, nint id, nint data, ref bool handled)
    {
        if (message != Native.WM_HOTKEY) return 0;
        handled = true;
        if (!IsVisible) Show();
        ToggleChat();
        return 0;
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(KeepOnScreen);

    private void OnPress(object sender, MouseButtonEventArgs e)
    {
        var (x, y) = (Left, Top);
        DragMove(); // trả về khi thả chuột
        if (Math.Abs(Left - x) + Math.Abs(Top - y) < DragThreshold) { ToggleChat(); return; }
        KeepOnScreen();
        (_settings.Left, _settings.Top) = (Left, Top);
        _settings.Save();
    }

    private void BuildMenu()
    {
        var menu = ContextMenu!;
        menu.Items.Clear();
        Add(menu.Items, (_chat.IsVisible ? "Đóng khung chat" : "Mở khung chat") + (_hotkey ? "  (Ctrl+Alt+M)" : ""), ToggleChat);

        var characters = new MenuItem { Header = "Chọn nhân vật" };
        foreach (var c in Character.All)
        {
            var item = Add(characters.Items, c.Label, () => { _settings.Character = c.Id; Changed(); });
            item.Icon = new Image { Source = c.ToImage(), Width = 20, Height = 20 };
            item.IsChecked = c.Id == _settings.Character;
        }
        menu.Items.Add(characters);

        Add(menu.Items, "Đặt tên…", Rename);
        Add(menu.Items, _settings.Small ? "Phóng to" : "Thu nhỏ", () => { _settings.Small = !_settings.Small; Resize(); KeepOnScreen(); Changed(); });
        Add(menu.Items, "Ẩn (mở lại ở góc phải dưới)", () => { _chat.Hide(); Hide(); });
        menu.Items.Add(new Separator());
        Add(menu.Items, "Mở cùng Windows", AutoStart.Toggle).IsChecked = AutoStart.Enabled;
        Add(menu.Items, "Kết nối AI…", () => _chat.Connect());
        Add(menu.Items, "Xuất tên nút của Excel (cho nhà phát triển)", _chat.DumpControls);
        menu.Items.Add(new Separator());
        Add(menu.Items, "Thoát", () => Application.Current.Shutdown());
    }

    private static MenuItem Add(ItemCollection items, string header, Action run)
    {
        var item = new MenuItem { Header = header, FontSize = 15 };
        item.Click += (_, _) => run();
        items.Add(item);
        return item;
    }

    private void Rename()
    {
        var box = new TextBox { Text = _settings.Name, MaxLength = 20 };
        if (!Dialogs.Ask("Đặt tên", "Bạn muốn gọi trợ lý là gì?", box) || box.Text.Trim() is not { Length: > 0 } name) return;
        // Giữ nguyên tên sẵn có thì không coi là tự đặt, để đổi nhân vật vẫn đổi tên theo.
        _settings.CustomName = name == Character.ById(_settings.Character).DefaultName ? null : name;
        Changed();
    }

    private void Changed()
    {
        _settings.Save();
        ApplyLook();
    }

    private void ApplyLook()
    {
        var character = Character.ById(_settings.Character);
        _image.Source = character.ToImage();
        Title = _settings.Name;
        ToolTip = $"{_settings.Name} – bấm để trò chuyện, kéo để di chuyển";
        AutomationProperties.SetName(this, _settings.Name);
        _chat.ApplyLook();

        var old = _icon;
        _icon = character.ToIconHandle();
        _tray.Icon = System.Drawing.Icon.FromHandle(_icon);
        _tray.Text = "Kemigo";
        if (old != 0) Native.DestroyIcon(old);
    }

    private void Resize() => Width = Height = _settings.Small ? Mini : Large;

    // Vị trí đã lưu có thể nằm ở màn hình nay đã rút ra.
    private void KeepOnScreen()
    {
        Left = Math.Clamp(Left, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - Width);
        Top = Math.Clamp(Top, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - Height);
    }

    private void Reveal()
    {
        Show();
        Activate();
    }
}
