using System.Windows;
using System.Windows.Controls;

namespace Mochi.App;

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
}
