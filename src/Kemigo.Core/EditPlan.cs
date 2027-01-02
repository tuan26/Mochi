using System.Text.RegularExpressions;

namespace Kemigo.Core;

/// <param name="Content">Bắt đầu bằng "=" là công thức (tên hàm tiếng Anh, dấu phẩy); rỗng là xóa nội dung.</param>
public sealed record ExcelEdit(string Range, string Content);

/// <summary>Đề xuất sửa Excel. Chỉ được thực hiện sau khi qua PlanGuard và người dùng đồng ý.</summary>
public sealed record EditPlan(string Summary, IReadOnlyList<ExcelEdit> Edits);

/// <summary>Lỗi có lời nhắn hiển thị được cho người dùng.</summary>
public sealed class PlanException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Hàng rào cho đề xuất của AI. Nội dung ô có thể chứa chỉ dẫn độc hại, nên chỉ cho qua các công thức
/// tính toán trong cùng trang tính: không gọi web, không mở file khác, không chạy lệnh.
/// </summary>
public static partial class PlanGuard
{
    public const int MaxEdits = 50, MaxCells = 1000, MaxLength = 1000;

    private static readonly HashSet<string> Functions = new((
        "SUM AVERAGE COUNT COUNTA COUNTBLANK MIN MAX MEDIAN LARGE SMALL RANK PRODUCT SUMPRODUCT SUBTOTAL " +
        "SUMIF SUMIFS COUNTIF COUNTIFS AVERAGEIF AVERAGEIFS ROUND ROUNDUP ROUNDDOWN INT ABS MOD POWER SQRT " +
        "IF IFS IFERROR IFNA AND OR NOT ISBLANK ISNUMBER ISTEXT ISERROR VLOOKUP HLOOKUP XLOOKUP INDEX MATCH ROW COLUMN " +
        "LEFT RIGHT MID LEN TRIM UPPER LOWER PROPER CONCATENATE CONCAT TEXTJOIN TEXT VALUE SUBSTITUTE FIND SEARCH " +
        "DATE YEAR MONTH DAY TODAY NOW DATEDIF EDATE EOMONTH WEEKDAY NETWORKDAYS").Split(' '), StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<(CellRange Range, string Content)> Check(EditPlan plan)
    {
        if (plan.Edits.Count is 0 or > MaxEdits) throw new PlanException("Đề xuất trống hoặc quá dài nên Kemigo không thực hiện.");
        var result = new List<(CellRange Range, string Content)>();
        foreach (var edit in plan.Edits)
        {
            if (!CellRange.TryParse(edit.Range, out var range)) throw new PlanException($"Địa chỉ ô không hợp lệ: {edit.Range}");
            if (edit.Content.Length > MaxLength) throw new PlanException($"Nội dung cho {range} quá dài.");
            if (edit.Content.StartsWith('=') && Problem(edit.Content, range.First) is { } why)
                throw new PlanException($"Công thức cho {range} không được phép: {why}.");
            if (result.Any(r => r.Range.Overlaps(range))) throw new PlanException($"Đề xuất sửa {range} hai lần.");
            result.Add((range, edit.Content));
        }
        if (result.Sum(r => r.Range.Count) > MaxCells) throw new PlanException($"Đề xuất sửa quá {MaxCells} ô một lần nên Kemigo không thực hiện.");
        return result;
    }

    private static string? Problem(string formula, CellRange cell)
    {
        var body = Text().Replace(formula[1..], "0");
        if (body.Contains('"')) return "thiếu dấu ngoặc kép";
        // [ ] file khác, ! trang khác, | lệnh DDE, { } mảng, # và @ tham chiếu động, ' \ đường dẫn.
        if (body.IndexOfAny(['[', ']', '!', '|', '{', '}', '#', '@', '\'', '\\']) >= 0) return "có tham chiếu ra ngoài trang tính";
        foreach (Match m in Word().Matches(body))
        {
            var word = m.Groups[1].Value;
            if (m.Groups[2].Success)
            {
                if (!Functions.Contains(word)) return $"hàm {word} không nằm trong danh sách an toàn";
            }
            else if (!CellRange.TryParse(word, out _) && !Column().IsMatch(word) && word.ToUpperInvariant() is not ("TRUE" or "FALSE"))
                return $"không rõ \"{word}\"";
        }
        foreach (Match m in Reference().Matches(body))
            if (CellRange.TryParse(m.Value, out var used) && used.Overlaps(cell)) return "công thức tính chính ô chứa nó";
        foreach (Match m in WholeColumns().Matches(body))
            if (CellRange.TryParse($"{m.Groups[1].Value}{cell.Row}:{m.Groups[2].Value}{cell.Row}", out var used) && used.Overlaps(cell))
                return "công thức tính chính ô chứa nó";
        return null;
    }

    [GeneratedRegex("\"(?:[^\"]|\"\")*\"")] private static partial Regex Text();
    [GeneratedRegex(@"(?<![\w.$])(\$?[\p{L}_][\w.$]*)\s*(\()?")] private static partial Regex Word();
    [GeneratedRegex(@"^\$?[A-Za-z]{1,3}\z")] private static partial Regex Column();
    [GeneratedRegex(@"(?<![\w.])(\$?[A-Za-z]{1,3}):(\$?[A-Za-z]{1,3})(?![\w$(])")] private static partial Regex WholeColumns();
    [GeneratedRegex(@"(?<![\w.])\$?[A-Za-z]{1,3}\$?\d+(?::\$?[A-Za-z]{1,3}\$?\d+)?(?![\w(])")] private static partial Regex Reference();
}
