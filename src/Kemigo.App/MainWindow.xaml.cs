using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Kemigo.Core;

namespace Kemigo.App;

public partial class MainWindow : Window
{
    private sealed record Snapshot(ExcelState State, Rect? Rect, string Target, string Note, long Ms);

    private readonly IReadOnlyList<Lesson> _lessons = LessonLibrary.Load();
    private readonly OverlayWindow _overlay = new();
    private CancellationTokenSource? _running;
    private LessonSession? _session;
    private Snapshot? _last;

    public MainWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();
        foreach (var lesson in _lessons)
        {
            var button = new Button { Content = lesson.Title, Padding = new(9, 4, 9, 4), Margin = new(0, 0, 6, 6), FontSize = 14 };
            button.Click += (_, _) => Start(lesson);
            LessonButtons.Children.Add(button);
        }
        ResetChat();
        // Đóng khung chat chỉ là ẩn đi; nhân vật vẫn ở trên màn hình.
        Closing += (_, e) => { e.Cancel = true; Stop(); CloseHelp(); _answering?.Cancel(); Hide(); };
    }

    internal void ApplyLook()
    {
        Title = NameText.Text = _settings.Name;
        Face.Source = Character.ById(_settings.Character).ToImage();
    }

    internal void ShowBeside(Rect companion)
    {
        var area = SystemParameters.WorkArea;
        var left = companion.Left - Width - 8;
        Left = left >= SystemParameters.VirtualScreenLeft ? left : companion.Right + 8;
        Top = Math.Clamp(companion.Bottom - Height, area.Top, Math.Max(area.Top, area.Bottom - Height));
        Show();
        Activate();
        Question.Focus();
    }

    private async void Start(Lesson lesson)
    {
        Stop();
        CloseHelp();
        var cancel = _running = new CancellationTokenSource();
        var session = _session = new LessonSession(lesson);
        SessionButtons.Visibility = Visibility.Visible;
        LessonCard.Visibility = Visibility.Visible;
        Say(lesson.Title, "Kemigo đang xem Excel…", "");
        try
        {
            while (!session.Finished)
            {
                var (step, cell, sheet) = (session.Current!, session.WatchedCell, session.WatchedSheet);
                var snapshot = await Task.Run(() => Capture(step, cell, sheet));
                if (cancel.IsCancellationRequested) return;

                // Đổi bước thì vị trí vừa tìm đã cũ, quét lại ngay.
                if (session.Update(snapshot.State)) { _overlay.Point(null); continue; }
                Show(session, snapshot);
                await Task.Delay(400, cancel.Token);
            }
            Stop();
            Say("🎉 " + lesson.Title, "Xong rồi! Bạn đã làm được.", "Muốn nhớ lâu, bạn hãy tự làm lại một lần.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (cancel.IsCancellationRequested) return;
            Stop();
            Say("Kemigo gặp lỗi", "Bạn thử chọn lại bài nhé.", $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    private static Snapshot Capture(Step step, string? watchedCell, string? watchedSheet)
    {
        var watch = Stopwatch.StartNew();
        var (state, cell) = ExcelReader.Read(step.Cell, watchedCell, watchedSheet);

        if (step.Cell is not null)
        {
            var note = state.Status != ExcelStatus.Ready ? ""
                : cell is null ? "Kemigo chưa thấy dữ liệu phù hợp trong trang tính này."
                : cell.Rect is null ? $"Hãy cuộn tới ô {cell.Address}." : $"Ô gợi ý: {cell.Address}";
            return new(state, cell?.Rect, cell?.Address ?? "", note, watch.ElapsedMilliseconds);
        }

        if (step.Controls.Count == 0 || ExcelProcessId() is not { } pid
            || state.Status is ExcelStatus.NotRunning or ExcelStatus.NoWorkbook)
            return new(state, null, "", "", watch.ElapsedMilliseconds);

        ControlSpot? spot = null;
        // Ribbon có thể vẽ lại giữa lúc quét; lượt sau sẽ thử lại.
        try { spot = RibbonLocator.Find(pid, step.Controls); }
        catch (ElementNotAvailableException) { }
        return new(state, spot?.Rect, spot?.Name ?? "",
            spot is null ? "Không tìm thấy nút. Bạn thử phóng to cửa sổ Excel nhé." : spot.Target.Hint ?? "",
            watch.ElapsedMilliseconds);
    }

    private void Show(LessonSession session, Snapshot s)
    {
        _last = s;
        var note = s.State.Status switch
        {
            ExcelStatus.NotRunning => "Kemigo chưa thấy Excel. Bạn hãy mở Excel lên.",
            ExcelStatus.NoWorkbook => "Hãy mở một file. Nếu thấy thanh vàng phía trên, bấm Bật chỉnh sửa (Enable Editing).",
            ExcelStatus.Busy when session.Current!.Done != StepCheck.SumEntered && s.Rect is null
                => "Excel đang nhập dở hoặc đang mở hộp thoại. Nhấn Enter hoặc Esc để tiếp tục.",
            _ => s.Note,
        };
        Say($"{session.Lesson.Title} – bước {session.Index + 1}/{session.Lesson.Steps.Count}", session.Current!.Text, note, "Vì sao? " + session.Current.Why);
        _overlay.Point(ExcelOrKemigoInFront() ? s.Rect : null);
    }

    private static int? ExcelProcessId()
    {
        // Excel có thể có nhiều cửa sổ; ưu tiên cửa sổ đang dùng.
        var front = Native.GetForegroundWindow();
        Native.GetWindowThreadProcessId(front, out var pid);
        using (var process = TryGetProcess(pid))
            if (string.Equals(process?.ProcessName, "EXCEL", StringComparison.OrdinalIgnoreCase)) return pid;
        var window = Native.FindWindow("XLMAIN", null);
        if (window == 0) return null;
        Native.GetWindowThreadProcessId(window, out pid);
        return pid;
    }

    private static Process? TryGetProcess(int pid)
    {
        try { return Process.GetProcessById(pid); }
        catch (ArgumentException) { return null; }
    }

    private static bool ExcelOrKemigoInFront()
    {
        Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out var pid);
        return pid == Environment.ProcessId || pid == ExcelProcessId();
    }

    private void Stop()
    {
        _running?.Cancel();
        _running = null;
        _session = null;
        _last = null;
        _overlay.Point(null);
        SessionButtons.Visibility = Visibility.Collapsed;
        // Nhả các tham chiếu COM, nếu không tiến trình Excel có thể còn chạy ngầm sau khi đóng.
        GC.Collect();
    }

    private void OnStopLesson(object sender, RoutedEventArgs e)
    {
        Stop();
        LessonCard.Visibility = Visibility.Collapsed;
    }

    private void OnRight(object sender, RoutedEventArgs e) => Record("dung");
    private void OnWrong(object sender, RoutedEventArgs e) => Record("sai");

    /// <summary>Ghi kết quả chấm tay để đo mốc 18/20. Lưu tại máy, không chứa nội dung ô.</summary>
    private void Record(string verdict)
    {
        if (_session is not { } session || _last is not { } last) return;
        try
        {
            Directory.CreateDirectory(AppSettings.Folder);
            var file = Path.Combine(AppSettings.Folder, "ket-qua.csv");
            if (!File.Exists(file)) File.WriteAllText(file, "thoi_gian,bai,buoc,muc_tieu,tim_thay,ms,danh_gia\n", new UTF8Encoding(true));
            File.AppendAllText(file, $"{DateTime.Now:s},{session.Lesson.Id},{session.Index + 1},\"{last.Target.Replace("\"", "\"\"")}\",{last.Rect is not null},{last.Ms},{verdict}\n");
            MessageBox.Show($"Đã ghi \"{verdict}\" vào:\n{file}", "Kemigo");
        }
        catch (IOException ex) { MessageBox.Show("Chưa ghi được. Hãy đóng file ket-qua.csv nếu đang mở.\n" + ex.Message, "Kemigo"); }
    }

    internal async void DumpControls()
    {
        if (ExcelProcessId() is not { } pid) { MessageBox.Show("Hãy mở Excel trước.", "Kemigo"); return; }
        try
        {
            var text = await Task.Run(() => RibbonLocator.Dump(pid));
            Directory.CreateDirectory(AppSettings.Folder);
            var file = Path.Combine(AppSettings.Folder, "ten-nut-excel.tsv");
            await File.WriteAllTextAsync(file, text, new UTF8Encoding(true));
            MessageBox.Show($"Đã lưu tại:\n{file}\n\nFile có thể chứa tên trang tính. Hãy xem lại trước khi gửi cho người khác.", "Kemigo");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Kemigo"); }
    }

    /// <summary>Mỗi lần mở là một bản mới, nên người dùng cứ thoải mái làm sai.</summary>
    private void OnPractice(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = Path.Combine(AppSettings.Folder, "luyen-tap");
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, $"Luyện tập {DateTime.Now:yyyyMMdd-HHmmss}.xlsx");
            using (var source = typeof(MainWindow).Assembly.GetManifestResourceStream("luyen-tap.xlsx")!)
            using (var target = File.Create(file)) source.CopyTo(target);
            using var _ = Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            AddBubble("Kemigo chưa mở được file luyện tập. Bạn kiểm tra máy đã cài Excel chưa nhé.", mine: false);
        }
    }

    private void Say(string heading, string instruction, string status, string why = "") =>
        (Heading.Text, Instruction.Text, Status.Text, Why.Text) = (heading, instruction, status, why);
}
