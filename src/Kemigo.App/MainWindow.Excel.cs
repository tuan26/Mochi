using System.Diagnostics;
using System.IO;
using System.Windows;
using Kemigo.Core;

namespace Kemigo.App;

/// <summary>Chế độ "Làm giúp tôi": đề xuất → xem trước → đồng ý → sao lưu → sửa → hoàn tác được.</summary>
public partial class MainWindow
{
    private PlanRunner? _plan;
    private CancellationTokenSource? _pointing;

    private async Task HelpWithExcel(string request)
    {
        Stop();
        CloseHelp();
        LessonCard.Visibility = Visibility.Collapsed;
        Question.Clear();
        AddBubble(request, mine: true);

        var cancel = _answering = new CancellationTokenSource();
        SetAnswering(true);
        try
        {
            var (sheet, grid) = await Task.Run(ExcelSheet.Open);
            var (plan, say) = LocalPlanner.Plan(request, grid);
            if (plan is null && say is null) (plan, say) = await AskAiForPlan(request, grid, cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            if (plan is null) { AddBubble(say!, mine: false); return; }

            var runner = await Task.Run(() => new PlanRunner(plan, sheet));
            cancel.Token.ThrowIfCancellationRequested();
            ShowPlan(runner, sheet);
        }
        catch (OperationCanceledException) { if (_answering == cancel) AddBubble("(Đã dừng, Kemigo chưa sửa gì.)", mine: false); }
        catch (Exception ex) { AddBubble(ExcelSheet.Explain(ex) ?? $"Kemigo gặp lỗi và chưa sửa gì ({ex.GetType().Name}).", mine: false); }
        finally
        {
            if (_answering == cancel) { _answering = null; SetAnswering(false); }
        }
    }

    private async Task<(EditPlan? Plan, string? Say)> AskAiForPlan(string request, SheetGrid grid, CancellationToken cancel)
    {
        if (!IsConnected(out var gateway) && (!Connect() || !IsConnected(out gateway)))
            return (null, "Việc này cần kết nối AI. Khi chưa có AI, Kemigo vẫn tính được tổng, trung bình, số lớn nhất và nhỏ nhất của một cột.");

        var extract = grid.Describe();
        var risky = SensitiveData.Find(extract);
        var warning = risky.Count == 0 ? "" : $"CHÚ Ý: phần này có vẻ chứa {string.Join(", ", risky)}.\n\n";
        if (!Dialogs.Confirm("Gửi dữ liệu cho AI?", warning +
            "Để làm việc này, Kemigo cần gửi phần trích dưới đây tới nhà cung cấp AI ở nước ngoài. Nếu có thông tin riêng tư, bạn hãy chọn Không gửi.",
            extract, "Gửi phần này", "Không gửi")) return (null, "Kemigo chưa gửi gì và chưa sửa gì.");
        return await new ChatClient(Http, gateway, _settings.Token).PlanExcel(request, extract, cancel);
    }

    private async void ShowPlan(PlanRunner runner, ExcelSheet sheet)
    {
        _plan = runner;
        HelpHeading.Text = runner.Summary == "" ? "Kemigo đề xuất sửa:" : runner.Summary;
        HelpDetail.Text = string.Join("\n", runner.Preview());
        HelpWarning.Text = runner.Overwrites > 0 ? $"Chú ý: {runner.Overwrites} ô đang có dữ liệu sẽ bị thay." : "";
        HelpWarning.Visibility = runner.Overwrites > 0 ? Visibility.Visible : Visibility.Collapsed;
        HelpNote.Text = "Kemigo sẽ sao lưu trước khi sửa và không tự lưu file.";
        HelpAsk.Visibility = Visibility.Visible;
        HelpDone.Visibility = Visibility.Collapsed;
        HelpCard.Visibility = Visibility.Visible;

        // Khoanh vùng sắp sửa cho tới khi người dùng quyết định.
        var pointing = _pointing = new CancellationTokenSource();
        try
        {
            while (true)
            {
                var rect = await Task.Run(() => sheet.ScreenRect(runner.Target));
                if (pointing.IsCancellationRequested) return;
                _overlay.Point(ExcelOrKemigoInFront() ? rect : null);
                await Task.Delay(400, pointing.Token);
            }
        }
        catch (OperationCanceledException) { }
    }

    private async void OnHelpYes(object sender, RoutedEventArgs e)
    {
        if (_plan is not { } plan) return;
        StopPointing();
        HelpAsk.Visibility = Visibility.Collapsed;
        try
        {
            var (backup, errors) = await Task.Run(plan.Apply);
            HelpHeading.Text = errors.Count == 0 ? "Xong rồi!" : "Đã sửa, nhưng có ô bị lỗi";
            HelpWarning.Text = errors.Count == 0 ? "" : $"Ô ra kết quả lỗi: {string.Join(", ", errors.Take(5))}. Bạn nên bấm Hoàn tác.";
            HelpWarning.Visibility = errors.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            HelpNote.Text = $"Bạn kiểm tra lại kết quả, rồi tự lưu file nếu ưng ý.\nBản sao lưu: {Path.GetFileName(backup)}";
            HelpDone.Visibility = Visibility.Visible;
        }
        catch (Exception ex) { Fail(ex); }
    }

    private async void OnHelpUndo(object sender, RoutedEventArgs e)
    {
        if (_plan is not { } plan) return;
        HelpDone.Visibility = Visibility.Collapsed;
        try
        {
            await Task.Run(plan.Undo);
            CloseHelp();
            AddBubble("Đã trả lại như trước khi sửa.", mine: false);
        }
        catch (Exception ex)
        {
            // Giữ các nút để người dùng thử lại hoặc mở bản sao lưu.
            HelpDone.Visibility = Visibility.Visible;
            AddBubble(ExcelSheet.Explain(ex) ?? "Kemigo chưa hoàn tác được. Bạn có thể lấy lại từ bản sao lưu.", mine: false);
        }
    }

    private void OnHelpNo(object sender, RoutedEventArgs e)
    {
        CloseHelp();
        AddBubble("Vâng, Kemigo chưa sửa gì.", mine: false);
    }

    private void OnHelpClose(object sender, RoutedEventArgs e) => CloseHelp();

    private void OnOpenBackups(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(ExcelSheet.BackupFolder);
        using var _ = Process.Start(new ProcessStartInfo(ExcelSheet.BackupFolder) { UseShellExecute = true });
    }

    private void Fail(Exception ex)
    {
        CloseHelp();
        AddBubble(ExcelSheet.Explain(ex) ?? $"Kemigo gặp lỗi ({ex.GetType().Name}). Bạn kiểm tra lại bảng tính nhé.", mine: false);
    }

    private void StopPointing()
    {
        _pointing?.Cancel();
        _pointing = null;
        _overlay.Point(null);
    }

    private void CloseHelp()
    {
        StopPointing();
        _plan = null;
        HelpCard.Visibility = Visibility.Collapsed;
    }
}
