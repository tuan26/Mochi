namespace Kemigo.Core;

/// <summary>Theo dõi người dùng đang ở bước nào. Chỉ đọc trạng thái, không bao giờ thao tác thay.</summary>
public sealed class LessonSession(Lesson lesson)
{
    public Lesson Lesson { get; } = lesson;
    public int Index { get; private set; }
    public bool Finished => Index >= Lesson.Steps.Count;
    public Step? Current => Finished ? null : Lesson.Steps[Index];

    /// <summary>Ô sẽ chứa tổng. Cần nhớ lại vì sau khi nhấn Enter, Excel chuyển sang ô khác.</summary>
    public string? WatchedCell { get; private set; }
    public string? WatchedSheet { get; private set; }

    /// <returns>true nếu bước hiện tại thay đổi.</returns>
    public bool Update(ExcelState state)
    {
        if (state.Status is ExcelStatus.NotRunning or ExcelStatus.NoWorkbook) return false;

        var before = Index;
        while (Current is { } step && IsDone(step.Done, state)) Index++;

        if (state.Status == ExcelStatus.Ready && !Finished)
        {
            // Người dùng nhấn Esc thay vì Enter: quay lại bước bấm nút.
            if (Current!.Done == StepCheck.SumEntered && Index > 0) Index--;

            if (IsDone(StepCheck.ReadyToSum, state))
                (WatchedCell, WatchedSheet) = (state.ActiveCell, state.Sheet);
        }
        return Index != before;
    }

    private static bool IsDone(StepCheck check, ExcelState s)
    {
        if (s.Status == ExcelStatus.Busy) return check == StepCheck.SumStarted;
        return check switch
        {
            StepCheck.ReadyToSum => s.ActiveCellEmpty && s.NumberAbove,
            StepCheck.SumStarted or StepCheck.SumEntered => IsSum(s.WatchedFormula),
            StepCheck.InsideData => s.ActiveCell != "" && !s.ActiveCellEmpty,
            StepCheck.HeaderSelected => s.HeaderRowSelected,
            StepCheck.FilterOn => s.FilterOn,
            StepCheck.PanesFrozen => s.PanesFrozen,
            StepCheck.HeaderBold => s.HeaderRowSelected && s.Bold,
            StepCheck.TextWrapped => !s.ActiveCellEmpty && s.Wrapped,
            _ => false,
        };
    }

    // Range.Formula luôn dùng tên hàm tiếng Anh, kể cả Excel tiếng Việt. Cột đang lọc sinh ra SUBTOTAL.
    private static bool IsSum(string formula) =>
        formula.StartsWith("=SUM(", StringComparison.OrdinalIgnoreCase) ||
        formula.StartsWith("=SUBTOTAL(", StringComparison.OrdinalIgnoreCase);
}
