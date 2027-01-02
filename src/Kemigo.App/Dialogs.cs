using System.Windows;
using System.Windows.Controls;

namespace Kemigo.App;

internal static class Dialogs
{
    /// <summary>Hộp thoại nhỏ gồm lời dẫn và các ô nhập. Trả về true khi bấm Lưu.</summary>
    public static bool Ask(string title, string text, params Control[] fields)
    {
        var panel = new StackPanel { Margin = new(18) };
        panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        foreach (var field in fields)
        {
            field.Margin = new(0, 10, 0, 0);
            field.Padding = new(6);
            panel.Children.Add(field);
        }
        var save = new Button { Content = "Lưu", IsDefault = true, Padding = new(18, 6, 18, 6) };
        var cancel = new Button { Content = "Hủy", IsCancel = true, Padding = new(18, 6, 18, 6), Margin = new(8, 0, 0, 0) };
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 16, 0, 0), Children = { save, cancel } });

        var window = new Window
        {
            Title = title, Content = panel, Width = 430, SizeToContent = SizeToContent.Height, FontSize = 16,
            ResizeMode = ResizeMode.NoResize, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        save.Click += (_, _) => window.DialogResult = true;
        window.Loaded += (_, _) => fields[0].Focus();
        return window.ShowDialog() == true;
    }

    /// <summary>Hỏi đồng ý và cho xem đúng nội dung liên quan. Mặc định an toàn: Enter hoặc đóng cửa sổ là không.</summary>
    public static bool Confirm(string title, string text, string detail, string yes, string no)
    {
        var agree = new Button { Content = yes, Padding = new(14, 6, 14, 6) };
        var refuse = new Button { Content = no, IsCancel = true, IsDefault = true, Padding = new(14, 6, 14, 6), Margin = new(8, 0, 0, 0) };
        var window = new Window
        {
            Title = title, Width = 520, SizeToContent = SizeToContent.Height, FontSize = 16,
            ResizeMode = ResizeMode.NoResize, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = new StackPanel
            {
                Margin = new(18),
                Children =
                {
                    new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                    new TextBox
                    {
                        Text = detail, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontSize = 13, Padding = new(6),
                        Height = 220, Margin = new(0, 12, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    },
                    new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 16, 0, 0), Children = { agree, refuse } },
                },
            },
        };
        agree.Click += (_, _) => window.DialogResult = true;
        return window.ShowDialog() == true;
    }
}
