using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.CSharp.RuntimeBinder;
using Kemigo.Core;

namespace Kemigo.App;

/// <summary>Nơi duy nhất trong Kemigo ghi vào Excel. Không bao giờ lưu file gốc.</summary>
internal sealed partial class ExcelSheet : ISheet
{
    private const int MaxCells = 200_000;
    public static readonly string BackupFolder = Path.Combine(AppSettings.Folder, "sao-luu");

    private readonly dynamic _app, _book, _sheet;

    private ExcelSheet(dynamic app, dynamic book, dynamic sheet) => (_app, _book, _sheet) = (app, book, sheet);

    /// <summary>Gắn với trang tính đang mở và đọc dữ liệu của nó vào bộ nhớ.</summary>
    public static (ExcelSheet Sheet, SheetGrid Grid) Open()
    {
        dynamic app = Native.GetRunningExcel() ?? throw new PlanException("Kemigo chưa thấy Excel. Bạn hãy mở file Excel rồi gửi lại nhé.");
        if (!(bool)app.Ready) throw new PlanException(Busy);
        dynamic book = app.ActiveWorkbook ?? throw new PlanException("Hãy mở một file Excel. Nếu thấy thanh vàng phía trên, bấm Bật chỉnh sửa (Enable Editing).");
        dynamic sheet = app.ActiveSheet, used = sheet.UsedRange, active = app.ActiveCell;
        int rows = used.Rows.Count, columns = used.Columns.Count;
        if ((long)rows * columns > MaxCells) throw new PlanException("Trang tính này quá lớn với bản thử nghiệm của Kemigo.");

        var (values, formulas) = (new object?[rows, columns], new string[rows, columns]);
        object? rawValues = used.Value2, rawFormulas = used.Formula;
        for (var r = 0; r < rows; r++)
            for (var c = 0; c < columns; c++)
            {
                // Vùng một ô trả về giá trị đơn thay vì mảng (đếm từ 1).
                var value = rawValues is object?[,] v ? v[r + 1, c + 1] : rawValues;
                values[r, c] = value is int ? "#LỖI" : value;
                formulas[r, c] = Convert.ToString(rawFormulas is object?[,] f ? f[r + 1, c + 1] : rawFormulas, CultureInfo.InvariantCulture) ?? "";
            }
        var grid = new SheetGrid((int)used.Row, (int)used.Column, values, formulas, new CellRange((int)active.Row, (int)active.Column));
        return (new ExcelSheet(app, book, sheet), grid);
    }

    public const string Busy = "Excel đang bận: có thể bạn đang nhập dở một ô hoặc đang mở hộp thoại. Nhấn Enter hoặc Esc trong Excel rồi thử lại nhé.";

    /// <returns>Lời nhắn cho người dùng, hoặc null nếu là lỗi ngoài dự kiến.</returns>
    public static string? Explain(Exception e) => e switch
    {
        PlanException or ChatException => e.Message,
        COMException => Busy,
        RuntimeBinderException => "Hãy bấm vào một ô trong bảng tính rồi gửi lại nhé.",
        _ => null,
    };

    public string? WhyLocked(CellRange range)
    {
        dynamic cells = Range(range);
        if ((bool)_sheet.ProtectContents) return "Trang tính này đang được khóa nên Kemigo không sửa được.";
        // Các thuộc tính này trả về null khi vùng có cả hai loại ô.
        if ((object?)cells.MergeCells is not false) return $"Vùng {range} có ô gộp nên Kemigo không sửa, để tránh làm lệch bảng.";
        if ((object?)cells.HasArray is not false || Spills(cells)) return $"Vùng {range} có công thức mảng nên Kemigo không sửa.";
        return null;
    }

    public CellContent Read(CellRange cell)
    {
        dynamic c = Range(cell);
        object? value = c.Value2;
        string formula = Convert.ToString((object?)c.Formula, CultureInfo.InvariantCulture) ?? "";
        return new(formula, IsText: value is string && !(bool)c.HasFormula, IsError: value is int);
    }

    public void Write(CellRange range, string content) => WithoutAutoFill(() =>
    {
        dynamic cells = Range(range);
        if (content == "") cells.ClearContents();
        else if (content.StartsWith('='))
        {
            cells.Formula = content;
            // Ô định dạng Text giữ công thức như chữ thường và không tính.
            if ((object?)cells.HasFormula is not true) throw new InvalidOperationException("Formula was stored as text");
        }
        else if (PlainNumber().IsMatch(content)) cells.Value2 = double.Parse(content, CultureInfo.InvariantCulture);
        else cells.Value2 = "'" + content; // giữ nguyên là chữ: "0912…" không mất số 0, "1/2" không thành ngày
    });

    public void Restore(CellRange cell, CellContent content) => WithoutAutoFill(() =>
    {
        dynamic c = Range(cell);
        if (content.IsEmpty) c.ClearContents();
        else if (content.IsText) c.Value2 = "'" + content.Formula;
        else c.Formula = content.Formula;
    });

    /// <summary>Trong Table, Excel tự điền công thức ra cả cột, tức là sửa ngoài phần người dùng đã xem trước.</summary>
    private void WithoutAutoFill(Action edit)
    {
        dynamic correct = _app.AutoCorrect;
        bool fill = correct.AutoFillFormulasInLists, expand = correct.AutoExpandListRange;
        try
        {
            correct.AutoFillFormulasInLists = false;
            correct.AutoExpandListRange = false;
            edit();
        }
        finally
        {
            correct.AutoFillFormulasInLists = fill;
            correct.AutoExpandListRange = expand;
        }
    }

    public string Backup()
    {
        try
        {
            Directory.CreateDirectory(BackupFolder);
            string name = _book.Name;
            if (Path.GetExtension(name) == "") name += ".xlsx"; // file mới, chưa lưu lần nào
            var path = Path.Combine(BackupFolder, $"{DateTime.Now:yyyyMMdd-HHmmss-fff} {name}");
            _book.SaveCopyAs(path);
            return File.Exists(path) ? path : throw new IOException("Backup file is missing");
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException)
        {
            throw new PlanException("Kemigo không sao lưu được file nên chưa sửa gì.", e);
        }
    }

    /// <summary>Vị trí trên màn hình, hoặc null nếu người dùng đang ở trang khác hay cần cuộn.</summary>
    public Rect? ScreenRect(CellRange range)
    {
        try
        {
            if ((string)_app.ActiveWorkbook.FullName != (string)_book.FullName || (string)_app.ActiveSheet.Name != (string)_sheet.Name) return null;
            return ExcelReader.ScreenRect(_app, Range(range));
        }
        catch (Exception e) when (e is COMException or RuntimeBinderException) { return null; }
    }

    private dynamic Range(CellRange range) => _sheet.Range[range.ToString()];

    private static bool Spills(dynamic cells)
    {
        try { return (object?)cells.HasSpill is not false; }
        catch (Exception e) when (e is COMException or RuntimeBinderException) { return false; } // Excel cũ chưa có mảng động
    }

    // Tối đa 15 chữ số như Excel; số bắt đầu bằng 0 (điện thoại, mã hàng) phải giữ là chữ.
    [GeneratedRegex(@"^-?(0|[1-9]\d{0,14})(\.\d{1,10})?\z")] private static partial Regex PlainNumber();
}
