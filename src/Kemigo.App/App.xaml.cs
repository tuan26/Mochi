using System.Windows;

namespace Kemigo.App;

public partial class App : Application
{
    private Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _single = new Mutex(true, "Kemigo.App.SingleInstance", out var first);
        if (!first)
        {
            MessageBox.Show("Kemigo đang chạy rồi. Bạn tìm nhân vật trên màn hình, hoặc ở góc phải dưới cạnh đồng hồ.", "Kemigo");
            Shutdown();
            return;
        }

        AutoStart.Refresh();
        var settings = AppSettings.Load(out var firstRun);
        var chat = new MainWindow(settings);
        var companion = new CompanionWindow(settings, chat);
        MainWindow = companion;
        companion.Show();
        if (firstRun) companion.ToggleChat();
    }
}
