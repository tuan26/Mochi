using System.Windows;

namespace Mochi.App;

public partial class App : Application
{
    private Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _single = new Mutex(true, "Mochi.App.SingleInstance", out var first);
        if (!first)
        {
            MessageBox.Show("Mochi đang chạy rồi. Bạn tìm Mochi trên màn hình, hoặc ở góc phải dưới cạnh đồng hồ.", "Mochi");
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
