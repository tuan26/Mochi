using System.Globalization;
using System.Text;

namespace Kemigo.Core;

/// <summary>Bản sao phần có dữ liệu của trang tính, nằm trong bộ nhớ máy người dùng.</summary>
/// <param name="Values">Giá trị (số là double).</param>
/// <param name="Formulas">Nội dung gốc; công thức bắt đầu bằng "=".</param>
public sealed record SheetGrid(int FirstRow, int FirstColumn, object?[,] Values, string[,] Formulas, CellRange Active)
{
    private const int HeadRows = 8, TailRows = 2, MaxColumns = 26, MaxCellLength = 40;

    public int LastRow => FirstRow + Values.GetLength(0) - 1;
    public int LastColumn => FirstColumn + Values.GetLength(1) - 1;

    private bool Inside(int row, int column) => row >= FirstRow && row <= LastRow && column >= FirstColumn && column <= LastColumn;
    public object? Value(int row, int column) => Inside(row, column) ? Values[row - FirstRow, column - FirstColumn] : null;
    public string Formula(int row, int column) => Inside(row, column) ? Formulas[row - FirstRow, column - FirstColumn] : "";

    /// <summary>Phần trích gửi cho AI: vài dòng đầu và cuối, đủ để hiểu bảng mà không gửi cả file.</summary>
    public string Describe()
    {
        var last = Math.Min(LastColumn, FirstColumn + MaxColumns - 1);
        var sb = new StringBuilder($"Vùng dữ liệu: {new CellRange(FirstRow, FirstColumn, LastRow, LastColumn)}. Ô đang chọn: {Active}.\n");
        for (var r = FirstRow; r <= LastRow; r++)
        {
            if (r == FirstRow + HeadRows && r <= LastRow - TailRows)
            {
                sb.Append("…\n");
                r = LastRow - TailRows + 1;
            }
            for (var c = FirstColumn; c <= last; c++)
            {
                var text = Formula(r, c).StartsWith('=') ? Formula(r, c) : Convert.ToString(Value(r, c), CultureInfo.InvariantCulture) ?? "";
                if (text == "") continue;
                text = text.ReplaceLineEndings(" ");
                sb.Append(new CellRange(r, c)).Append(": ").Append(text.Length > MaxCellLength ? text[..MaxCellLength] + "…" : text).Append(" | ");
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }
}
