using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.CSharp.RuntimeBinder;
using Kemigo.Core;

namespace Kemigo.App;

internal sealed record CellSpot(string Address, Rect? Rect);

/// <summary>Chỉ đọc Excel qua COM. Không có lệnh nào ghi hay thay đổi file.</summary>
internal static class ExcelReader
{
    private const int XlUp = -4162, XlToLeft = -4159;
    private const int MaxColumns = 50;
    private const int RpcServerUnavailable = unchecked((int)0x800706BA), RpcDisconnected = unchecked((int)0x80010108);

    public static (ExcelState State, CellSpot? Spot) Read(CellTarget? target, string? watchedCell, string? watchedSheet)
    {
        try
        {
            dynamic? app = Native.GetRunningExcel();
            if (app is null) return (new(ExcelStatus.NotRunning), null);
            if (!(bool)app.Ready) return (new(ExcelStatus.Busy), null);
            // Cũng là null khi file đang ở Chế độ xem được bảo vệ (Protected View).
            if (app.ActiveWorkbook is null) return (new(ExcelStatus.NoWorkbook), null);
            try
            {
                return ((ExcelState)ReadState(app, watchedCell, watchedSheet),
                        target is { } t ? (CellSpot?)Locate(app, t) : null);
            }
            catch (RuntimeBinderException)
            {
                // Đang chọn biểu đồ hoặc hình, không phải ô.
                return (new(ExcelStatus.Ready) { ActiveCellEmpty = true }, null);
            }
        }
        catch (COMException e) when (e.HResult is RpcServerUnavailable or RpcDisconnected)
        {
            return (new(ExcelStatus.NotRunning), null);
        }
        catch (COMException)
        {
            // Excel từ chối mọi lệnh gọi khi đang nhập dở trong ô hoặc đang mở hộp thoại.
            return (new(ExcelStatus.Busy), null);
        }
    }

    private static ExcelState ReadState(dynamic app, string? watchedCell, string? watchedSheet)
    {
        dynamic sheet = app.ActiveSheet, cell = app.ActiveCell, selection = app.Selection, window = app.ActiveWindow;
        int row = cell.Row, column = cell.Column;
        string name = sheet.Name;
        dynamic? table = cell.ListObject;
        int lastHeader = sheet.Cells[1, sheet.Columns.Count].End[XlToLeft].Column;
        object? bold = selection.Font.Bold, wrap = cell.WrapText;

        return new(ExcelStatus.Ready)
        {
            Sheet = name,
            ActiveCell = Address(cell),
            ActiveCellEmpty = IsEmpty(cell),
            NumberAbove = row > 1 && (object?)sheet.Cells[row - 1, column].Value2 is double,
            HeaderRowSelected = (int)selection.Row == 1 && (int)selection.Rows.Count == 1
                && (int)selection.Column + (int)selection.Columns.Count - 1 >= lastHeader
                && !IsEmpty(sheet.Cells[1, lastHeader]),
            FilterOn = (bool)sheet.AutoFilterMode || (table is not null && (bool)table.ShowAutoFilter),
            PanesFrozen = (bool)window.FreezePanes && (int)window.SplitRow > 0,
            Bold = bold is true,
            Wrapped = wrap is true,
            WatchedFormula = watchedCell is not null && watchedSheet == name
                ? Convert.ToString((object?)sheet.Range[watchedCell].Formula) ?? "" : "",
        };
    }

    private static CellSpot? Locate(dynamic app, CellTarget target)
    {
        dynamic sheet = app.ActiveSheet;
        dynamic? range = target switch
        {
            CellTarget.SumCell => FindSumCell(app, sheet),
            CellTarget.FirstDataCell => FindFirstDataCell(sheet),
            _ => FindHeader(sheet),
        };
        return range is null ? null : new CellSpot((string)Address(range), (Rect?)ScreenRect(app, range));
    }

    private static dynamic? FindSumCell(dynamic app, dynamic sheet)
    {
        dynamic used = sheet.UsedRange;
        int first = used.Column, count = Math.Min((int)used.Columns.Count, MaxColumns);
        int active = app.ActiveCell.Column, rows = sheet.Rows.Count;
        // Ưu tiên cột người dùng đang đứng, sau đó mới dò từ trái sang.
        foreach (var column in Enumerable.Range(first, count).Prepend(active))
        {
            dynamic last = sheet.Cells[rows, column].End[XlUp];
            string formula = Convert.ToString((object?)last.Formula) ?? "";
            if ((object?)last.Value2 is double && !formula.StartsWith("=SUM(") && !formula.StartsWith("=SUBTOTAL("))
                return sheet.Cells[(int)last.Row + 1, column];
        }
        return null;
    }

    private static dynamic? FindFirstDataCell(dynamic sheet)
    {
        dynamic used = sheet.UsedRange;
        int rows = Math.Min((int)used.Rows.Count, 20), columns = Math.Min((int)used.Columns.Count, 20);
        object? values = used.Resize[rows, columns].Value2;
        if (values is not object?[,] grid) return values is null ? null : used.Cells[1, 1];
        for (var r = 1; r <= rows; r++)
            for (var c = 1; c <= columns; c++)
                if (grid[r, c] is not null) return used.Cells[r, c];
        return null;
    }

    private static dynamic? FindHeader(dynamic sheet)
    {
        dynamic last = sheet.Cells[1, sheet.Columns.Count].End[XlToLeft];
        return IsEmpty(last) ? null : sheet.Range[sheet.Cells[1, 1], last];
    }

    /// <summary>Tọa độ pixel của phần đang nhìn thấy; null nếu phải cuộn mới thấy.</summary>
    internal static Rect? ScreenRect(dynamic app, dynamic range)
    {
        dynamic panes = app.ActiveWindow.Panes;
        for (int i = 1, n = panes.Count; i <= n; i++)
        {
            dynamic pane = panes[i];
            dynamic? visible = app.Intersect(pane.VisibleRange, range);
            if (visible is null) continue;
            double left = visible.Left, top = visible.Top, width = visible.Width, height = visible.Height;
            int x1 = pane.PointsToScreenPixelsX((int)Math.Round(left)), y1 = pane.PointsToScreenPixelsY((int)Math.Round(top));
            int x2 = pane.PointsToScreenPixelsX((int)Math.Round(left + width)), y2 = pane.PointsToScreenPixelsY((int)Math.Round(top + height));
            if (x2 > x1 && y2 > y1) return new Rect(x1, y1, x2 - x1, y2 - y1);
        }
        return null;
    }

    private static string Address(dynamic range) => (string)range.Address[false, false];
    private static bool IsEmpty(dynamic cell) => string.IsNullOrEmpty(Convert.ToString((object?)cell.Formula));
}
