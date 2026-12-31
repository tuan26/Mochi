using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Mochi.Core;

namespace Mochi.App;

public partial class MainWindow : Window
{
    private sealed record Snapshot(ExcelState State, Rect? Rect, string Target, string Note, long Ms);

    private static readonly string DataFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mochi");

    private readonly IReadOnlyList<Lesson> _lessons = LessonLibrary.Load();
    private readonly OverlayWindow _overlay = new();
    private CancellationTokenSource? _running;
    private LessonSession? _session;
    private Snapshot? _last;

    public MainWindow()
    {
        InitializeComponent();
        foreach (var lesson in _lessons)
        {
            var button = new Button { Content = lesson.Title, Padding = new(10, 5, 10, 5), Margin = new(0, 0, 6, 6), FontSize = 15 };
            button.Click += (_, _) => Start(lesson);
            LessonButtons.Children.Add(button);
        }
        Say("Chào bạn!", "Mở file Excel, rồi chọn một bài hoặc gõ câu hỏi.", "Mochi chỉ xem và chỉ chỗ, không tự sửa file của bạn.");
        Loaded += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth - 24;
            Top = Math.Max(area.Top, area.Bottom - ActualHeight - 24);
        };
        Closed += (_, _) => _running?.Cancel();
    }

    private void OnAsk(object sender, RoutedEventArgs e)
    {
        if (LessonMatcher.Find(Question.Text, _lessons) is { } lesson) { Start(lesson); return; }
        Stop();
        Say("Mochi chưa có bài này", "Bạn thử chọn một bài có sẵn ở trên nhé.", "Bản thử nghiệm này chưa kết nối AI.");
    }

    private async void Start(Lesson lesson)
    {
        Stop();
        var cancel = _running = new CancellationTokenSource();
        var session = _session = new LessonSession(lesson);
        SessionButtons.Visibility = Visibility.Visible;
        Say(lesson.Title, "Mochi đang xem Excel…", "");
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
            Say("Mochi gặp lỗi", "Bạn thử chọn lại bài nhé.", $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    private static Snapshot Capture(Step step, string? watchedCell, string? watchedSheet)
    {
        var watch = Stopwatch.StartNew();
        var (state, cell) = ExcelReader.Read(step.Cell, watchedCell, watchedSheet);

        if (step.Cell is not null)
        {
            var note = state.Status != ExcelStatus.Ready ? ""
                : cell is null ? "Mochi chưa thấy dữ liệu phù hợp trong trang tính này."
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
            ExcelStatus.NotRunning => "Mochi chưa thấy Excel. Bạn hãy mở Excel lên.",
            ExcelStatus.NoWorkbook => "Hãy mở một file. Nếu thấy thanh vàng phía trên, bấm Bật chỉnh sửa (Enable Editing).",
            ExcelStatus.Busy when session.Current!.Done != StepCheck.SumEntered && s.Rect is null
                => "Excel đang nhập dở hoặc đang mở hộp thoại. Nhấn Enter hoặc Esc để tiếp tục.",
            _ => s.Note,
        };
        Say($"{session.Lesson.Title} – bước {session.Index + 1}/{session.Lesson.Steps.Count}", session.Current!.Text, note);
        _overlay.Point(ExcelOrMochiInFront() ? s.Rect : null);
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

    private static bool ExcelOrMochiInFront()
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

    private void OnStop(object sender, RoutedEventArgs e)
    {
        Stop();
        Say("Đã dừng", "Bạn có thể chọn bài khác bất cứ lúc nào.", "");
    }

    private void OnRight(object sender, RoutedEventArgs e) => Record("dung");
    private void OnWrong(object sender, RoutedEventArgs e) => Record("sai");

    /// <summary>Ghi kết quả chấm tay để đo mốc 18/20. Lưu tại máy, không chứa nội dung ô.</summary>
    private void Record(string verdict)
    {
        if (_session is not { } session || _last is not { } last) return;
        try
        {
            Directory.CreateDirectory(DataFolder);
            var file = Path.Combine(DataFolder, "ket-qua.csv");
            if (!File.Exists(file)) File.WriteAllText(file, "thoi_gian,bai,buoc,muc_tieu,tim_thay,ms,danh_gia\n", new UTF8Encoding(true));
            File.AppendAllText(file, $"{DateTime.Now:s},{session.Lesson.Id},{session.Index + 1},\"{last.Target.Replace("\"", "\"\"")}\",{last.Rect is not null},{last.Ms},{verdict}\n");
            MessageBox.Show(this, $"Đã ghi \"{verdict}\" vào:\n{file}", "Mochi");
        }
        catch (IOException ex) { MessageBox.Show(this, "Chưa ghi được. Hãy đóng file ket-qua.csv nếu đang mở.\n" + ex.Message, "Mochi"); }
    }

    private async void OnDump(object sender, RoutedEventArgs e)
    {
        if (ExcelProcessId() is not { } pid) { MessageBox.Show(this, "Hãy mở Excel trước.", "Mochi"); return; }
        try
        {
            var text = await Task.Run(() => RibbonLocator.Dump(pid));
            Directory.CreateDirectory(DataFolder);
            var file = Path.Combine(DataFolder, "ten-nut-excel.tsv");
            await File.WriteAllTextAsync(file, text, new UTF8Encoding(true));
            MessageBox.Show(this, $"Đã lưu tại:\n{file}\n\nFile có thể chứa tên trang tính. Hãy xem lại trước khi gửi cho người khác.", "Mochi");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Mochi"); }
    }

    private void Say(string heading, string instruction, string status) =>
        (Heading.Text, Instruction.Text, Status.Text) = (heading, instruction, status);
}
