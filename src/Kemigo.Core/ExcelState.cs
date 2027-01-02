namespace Kemigo.Core;

public enum ExcelStatus
{
    NotRunning,
    NoWorkbook,
    /// <summary>Excel từ chối trả lời: đang nhập dở trong ô hoặc đang mở hộp thoại.</summary>
    Busy,
    Ready,
}

/// <summary>Ảnh chụp trạng thái Excel. Chỉ nằm trong bộ nhớ máy người dùng.</summary>
public sealed record ExcelState(ExcelStatus Status)
{
    public string Sheet { get; init; } = "";
    public string ActiveCell { get; init; } = "";
    public bool ActiveCellEmpty { get; init; }
    public bool NumberAbove { get; init; }
    public bool HeaderRowSelected { get; init; }
    public bool FilterOn { get; init; }
    public bool PanesFrozen { get; init; }
    public bool Bold { get; init; }
    public bool Wrapped { get; init; }
    /// <summary>Công thức tại ô đang được theo dõi (ô sẽ chứa tổng).</summary>
    public string WatchedFormula { get; init; } = "";
}
