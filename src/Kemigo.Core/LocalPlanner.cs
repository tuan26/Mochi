namespace Kemigo.Core;

/// <summary>Các việc Excel phổ biến làm được ngay trên máy: không cần AI, không gửi dữ liệu, 0đ.</summary>
public static class LocalPlanner
{
    private static readonly (string Phrase, string Function, string Label)[] Jobs =
    [
        ("tinh tong", "SUM", "tổng"), ("cong", "SUM", "tổng"), ("tong", "SUM", "tổng"),
        ("trung binh", "AVERAGE", "trung bình"),
        ("lon nhat", "MAX", "số lớn nhất"), ("cao nhat", "MAX", "số lớn nhất"),
        ("nho nhat", "MIN", "số nhỏ nhất"), ("thap nhat", "MIN", "số nhỏ nhất"),
    ];

    // Có các từ này thì yêu cầu phức tạp hơn một phép tính trên cả cột.
    private static readonly string[] Complex = ["theo", "neu", "tung", "moi", "nhan", "chia", "tru", "dieu kien", "loc", "so sanh", "hang", "dong"];

    private const int MaxWords = 12;

    /// <returns>Plan nếu làm được; Say nếu cần người dùng làm rõ; cả hai null nếu nên hỏi AI.</returns>
    public static (EditPlan? Plan, string? Say) Plan(string request, SheetGrid grid)
    {
        var text = $" {LessonMatcher.Normalize(request, keepMarks: false)} ";
        bool Has(string phrase) => text.Contains($" {phrase} ");

        var jobs = Jobs.Where(j => Has(j.Phrase)).DistinctBy(j => j.Function).ToList();
        if (jobs.Count != 1 || text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > MaxWords) return default;
        var job = jobs[0];

        var columns = Enumerable.Range(grid.FirstColumn, grid.LastColumn - grid.FirstColumn + 1)
            .Select(c => NumberColumn.Find(grid, c)).OfType<NumberColumn>().ToList();
        // "Tính tổng tiền hàng": chữ "hàng" thuộc tên cột, không phải yêu cầu phức tạp.
        var rest = columns.Select(c => LessonMatcher.Normalize(c.Header, keepMarks: false)).Where(h => h != "")
            .OrderByDescending(h => h.Length).Aggregate(text, (t, h) => t.Replace($" {h} ", " "));
        if (Complex.Any(w => rest.Contains($" {w} "))) return default;
        if (columns.Count == 0) return (null, "Kemigo chưa thấy cột số nào trong trang tính này.");

        // Tên cột trong câu nói > cột đang chọn > cột số duy nhất. Tên dài nhất thắng: "tiền thưởng" hơn "tiền".
        var named = columns.Where(c => c.Header != "" && Has(LessonMatcher.Normalize(c.Header, keepMarks: false)))
            .GroupBy(c => c.Header.Length).MaxBy(g => g.Key)?.ToList();
        var column = named is { Count: 1 } ? named[0]
            : named is { Count: > 1 } ? null
            : columns.FirstOrDefault(c => c.Column == grid.Active.Column) ?? (columns.Count == 1 ? columns[0] : null);
        if (column is null) return (null, "Bạn muốn tính cột nào? Hãy bấm vào một ô trong cột đó rồi gửi lại nhé.");
        if (column.Mixed) return default;
        if (column.HasTotal) return (null, $"Cột {CellRange.Name(column.Column)} đã có ô kết quả ở cuối ({new CellRange(column.Last, column.Column)}).");

        var source = new CellRange(column.First, column.Column, column.Last, column.Column);
        var label = column.Header == "" ? CellRange.Name(column.Column) : $"{CellRange.Name(column.Column)} ({column.Header})";
        return (new($"Tính {job.Label} cột {label}, từ dòng {column.First} đến dòng {column.Last}.",
            [new(new CellRange(column.Last + 1, column.Column).ToString(), $"={job.Function}({source})")]), null);
    }

    /// <param name="Mixed">Có chữ xen giữa các số, nên không chắc bảng bắt đầu ở đâu.</param>
    private sealed record NumberColumn(int Column, int First, int Last, string Header, bool HasTotal, bool Mixed)
    {
        public static NumberColumn? Find(SheetGrid grid, int column)
        {
            var last = grid.LastRow;
            while (last >= grid.FirstRow && grid.Value(last, column) is null) last--;
            if (last < grid.FirstRow || grid.Value(last, column) is not double) return null;

            var first = last;
            var row = last - 1;
            for (; row >= grid.FirstRow && grid.Value(row, column) is null or double; row--)
                if (grid.Value(row, column) is double) first = row;
            var header = row >= grid.FirstRow ? grid.Value(row, column) as string ?? "" : "";
            var mixed = false;
            for (; row >= grid.FirstRow; row--) mixed |= grid.Value(row, column) is double;

            var bottom = grid.Formula(last, column);
            var total = Jobs.Select(j => j.Function).Append("SUBTOTAL").Any(f => bottom.StartsWith($"={f}(", StringComparison.OrdinalIgnoreCase));
            return new(column, first, last, header.Trim(), total, mixed);
        }
    }
}
