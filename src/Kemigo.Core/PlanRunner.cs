namespace Kemigo.Core;

/// <param name="IsText">Chữ thật, kể cả chữ trông như số ("0912…").</param>
public readonly record struct CellContent(string Formula, bool IsText = false, bool IsError = false)
{
    public bool IsEmpty => Formula == "";
}

/// <summary>Một trang tính cụ thể đang mở. Không phải "trang đang chọn", vì người dùng có thể đã chuyển trang.</summary>
public interface ISheet
{
    /// <returns>Lý do không sửa được, hoặc null.</returns>
    string? WhyLocked(CellRange range);
    CellContent Read(CellRange cell);
    void Write(CellRange range, string content);
    void Restore(CellRange cell, CellContent content);
    /// <returns>Đường dẫn bản sao lưu.</returns>
    string Backup();
}

/// <summary>Sửa Excel an toàn: xem trước, sao lưu, kiểm tra lại, hoàn tác được. Không bao giờ lưu file thay người dùng.</summary>
public sealed class PlanRunner
{
    private readonly ISheet _sheet;
    private readonly IReadOnlyList<(CellRange Range, string Content)> _edits;
    private readonly Dictionary<CellRange, CellContent> _before;
    private Dictionary<CellRange, CellContent>? _after;

    public string Summary { get; }
    public CellRange Target => _edits[0].Range;
    public int Overwrites { get; }

    /// <summary>Kiểm tra đề xuất và chụp nội dung hiện tại. Chưa sửa gì.</summary>
    public PlanRunner(EditPlan plan, ISheet sheet)
    {
        (_sheet, _edits, Summary) = (sheet, PlanGuard.Check(plan), plan.Summary);
        foreach (var (range, _) in _edits)
            if (sheet.WhyLocked(range) is { } why) throw new PlanException(why);
        _before = ReadAll();
        Overwrites = _before.Values.Count(c => !c.IsEmpty);
    }

    public IEnumerable<string> Preview() => _edits.Select(e =>
    {
        var content = e.Content == "" ? "(xóa nội dung)" : e.Content;
        if (e.Range.Count == 1) return $"{e.Range}: {(_before[e.Range].IsEmpty ? "ô trống" : _before[e.Range].Formula)} → {content}";
        var filled = e.Range.Cells().Count(c => !_before[c].IsEmpty);
        return $"{e.Range} ({e.Range.Count} ô{(filled > 0 ? $", {filled} ô đang có dữ liệu" : "")}) → {content}";
    });

    /// <returns>Đường dẫn sao lưu và các ô ra kết quả lỗi.</returns>
    public (string Backup, IReadOnlyList<CellRange> Errors) Apply()
    {
        if (_after is not null) throw new InvalidOperationException("Already applied");
        if (Changed(_before)) throw new PlanException("Bảng tính vừa thay đổi so với lúc xem trước nên Kemigo chưa sửa gì. Bạn gửi lại yêu cầu nhé.");
        var backup = _sheet.Backup();
        try
        {
            foreach (var (range, content) in _edits) _sheet.Write(range, content);
            _after = ReadAll();
        }
        catch (Exception e)
        {
            // Làm dở thì trả lại như cũ.
            try { RestoreAll(); }
            catch (Exception) { throw new PlanException($"Kemigo sửa dở thì gặp lỗi và chưa trả lại được hết. Bản sao lưu ở: {backup}", e); }
            throw new PlanException("Excel không cho sửa nên Kemigo đã trả lại như cũ.", e);
        }
        return (backup, _after.Where(c => c.Value.IsError).Select(c => c.Key).ToList());
    }

    public void Undo()
    {
        if (_after is null) return;
        if (Changed(_after)) throw new PlanException("Các ô này đã được sửa tiếp nên Kemigo không hoàn tác, để khỏi mất phần bạn mới làm. Bạn có thể lấy lại từ bản sao lưu.");
        RestoreAll();
        _after = null;
    }

    private Dictionary<CellRange, CellContent> ReadAll() => _edits.SelectMany(e => e.Range.Cells()).ToDictionary(c => c, _sheet.Read);
    // Bỏ qua IsError: kết quả có thể đổi theo ô khác dù nội dung ô vẫn nguyên.
    private bool Changed(Dictionary<CellRange, CellContent> expected) =>
        expected.Any(e => _sheet.Read(e.Key) is var now && (now.Formula, now.IsText) != (e.Value.Formula, e.Value.IsText));

    private void RestoreAll()
    {
        foreach (var (cell, content) in _before) _sheet.Restore(cell, content);
    }
}
