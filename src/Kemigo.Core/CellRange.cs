using System.Text.RegularExpressions;

namespace Kemigo.Core;

/// <summary>Vùng ô trên một trang tính, đếm từ 1.</summary>
public readonly partial record struct CellRange(int Row, int Column, int LastRow, int LastColumn)
{
    private const int MaxRow = 1_048_576, MaxColumn = 16_384;

    public CellRange(int row, int column) : this(row, column, row, column) { }

    public long Count => (long)(LastRow - Row + 1) * (LastColumn - Column + 1);
    public CellRange First => new(Row, Column);
    public bool Overlaps(CellRange o) => Row <= o.LastRow && o.Row <= LastRow && Column <= o.LastColumn && o.Column <= LastColumn;

    public IEnumerable<CellRange> Cells()
    {
        for (var r = Row; r <= LastRow; r++)
            for (var c = Column; c <= LastColumn; c++)
                yield return new(r, c);
    }

    public override string ToString() =>
        Count == 1 ? Name(Column) + Row : $"{Name(Column)}{Row}:{Name(LastColumn)}{LastRow}";

    public static bool TryParse(string? text, out CellRange range)
    {
        range = default;
        var m = Pattern().Match((text ?? "").Trim().Replace("$", "").ToUpperInvariant());
        if (!m.Success) return false;
        int c1 = Index(m.Groups[1].Value), r1 = int.Parse(m.Groups[2].Value);
        var (c2, r2) = m.Groups[3].Success ? (Index(m.Groups[3].Value), int.Parse(m.Groups[4].Value)) : (c1, r1);
        range = new(Math.Min(r1, r2), Math.Min(c1, c2), Math.Max(r1, r2), Math.Max(c1, c2));
        return range.Row >= 1 && range.LastRow <= MaxRow && range.LastColumn <= MaxColumn;
    }

    public static string Name(int column)
    {
        var name = "";
        for (; column > 0; column = (column - 1) / 26) name = (char)('A' + (column - 1) % 26) + name;
        return name;
    }

    private static int Index(string name) => name.Aggregate(0, (n, c) => n * 26 + c - 'A' + 1);

    [GeneratedRegex(@"^([A-Z]{1,3})(\d{1,7})(?::([A-Z]{1,3})(\d{1,7}))?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
