using Kemigo.Core;
using Xunit;

namespace Kemigo.Core.Tests;

public class ExcelEditTests
{
    private static SheetGrid Grid(string active, params object?[][] rows)
    {
        var (values, formulas) = (new object?[rows.Length, rows[0].Length], new string[rows.Length, rows[0].Length]);
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < rows[0].Length; c++)
            {
                var v = rows[r][c] is int i ? (double)i : rows[r][c];
                formulas[r, c] = $"{v}";
                values[r, c] = v is string s && s.StartsWith('=') ? 1.0 : v;
            }
        CellRange.TryParse(active, out var cell);
        return new(1, 1, values, formulas, cell);
    }

    private static SheetGrid Sales(string active = "E5") => Grid(active,
        ["Tên", "Số lượng", "Tiền", "Tiền thưởng"], ["An", 1, 10, 5], ["Bình", 2, null, 5], ["Chi", 3, 30, 5]);

    [Theory]
    [InlineData("B2", "B2")]
    [InlineData("$aa$10:B2", "B2:AA10")]
    [InlineData("XFD1048576", "XFD1048576")]
    public void Parses_ranges(string text, string expected)
    {
        Assert.True(CellRange.TryParse(text, out var r));
        Assert.Equal(expected, r.ToString());
    }

    [Theory]
    [InlineData("")] [InlineData("A0")] [InlineData("XFE1")] [InlineData("A1048577")] [InlineData("Sheet2!A1")] [InlineData("A:A")] [InlineData("A1\n")]
    public void Rejects_bad_ranges(string text) => Assert.False(CellRange.TryParse(text, out _) && text.Trim() == text);

    [Theory]
    [InlineData("tính tổng cột Tiền", "E5", "C5", "=SUM(C2:C4)")]
    [InlineData("tính tổng tiền thưởng", "E5", "D5", "=SUM(D2:D4)")]
    [InlineData("tinh trung binh so luong", "E5", "B5", "=AVERAGE(B2:B4)")]
    [InlineData("số lớn nhất", "B3", "B5", "=MAX(B2:B4)")]
    public void Plans_common_jobs_locally(string request, string active, string cell, string formula)
    {
        var (plan, _) = LocalPlanner.Plan(request, Sales(active));
        Assert.Equal(new ExcelEdit(cell, formula), Assert.Single(plan!.Edits));
        PlanGuard.Check(plan);
    }

    [Theory]
    [InlineData("tính tổng tiền theo từng nhân viên")]
    [InlineData("nhân số lượng với tiền")]
    [InlineData("tính tổng và trung bình")]
    [InlineData("viết hoa tên")]
    public void Leaves_harder_jobs_to_ai(string request) => Assert.Equal(default, LocalPlanner.Plan(request, Sales()));

    [Fact]
    public void Words_in_a_column_name_do_not_need_ai()
    {
        var grid = Grid("A1", ["Tiền hàng", "Phí"], [5, 1]);
        Assert.Equal("=SUM(A2)", LocalPlanner.Plan("tính tổng tiền hàng", grid).Plan!.Edits[0].Content);
        Assert.Equal(default, LocalPlanner.Plan("tính tổng tiền hàng theo phí", grid));
    }

    [Fact]
    public void Asks_when_column_is_unclear_or_done()
    {
        Assert.Contains("cột nào", LocalPlanner.Plan("tính tổng", Sales()).Say);
        Assert.Contains("đã có", LocalPlanner.Plan("tính tổng", Grid("A1", ["Tiền"], [5], ["=SUM(A2:A2)"])).Say);
        Assert.Contains("chưa thấy", LocalPlanner.Plan("tính tổng", Grid("A1", ["Tên"])).Say);
        // Chữ xen giữa số: không đoán phạm vi.
        Assert.Equal(default, LocalPlanner.Plan("tính tổng", Grid("A1", ["Tiền"], [5], ["chưa có"], [6])));
    }

    [Theory]
    [InlineData("=SUM(A1:A9)")] [InlineData("=IF(A1>1E3,\"có [x]! \"\"ok\"\"\",ROUND($A$1*0.1,2))")] [InlineData("=SUMIF(A:A,\"x\",C:C)")]
    [InlineData("=TRUE")] [InlineData("chữ thường")] [InlineData("")]
    public void Allows_safe_content(string content) => PlanGuard.Check(new("", [new("B1", content)]));

    [Theory]
    [InlineData("=WEBSERVICE(\"http://x/\"&A1)")] [InlineData("=HYPERLINK(\"http://x\")")] [InlineData("=IMAGE(\"http://x\")")]
    [InlineData("=cmd|'/c calc'!A1")] [InlineData("=[f.xlsx]S!A1")] [InlineData("='C:\\f.xlsx'!A1")] [InlineData("=Sheet2!A1")]
    [InlineData("=CALL(\"a\")")] [InlineData("=SUM(A1, webservice (\"x\"))")] [InlineData("=TenLa")] [InlineData("=\"a")]
    [InlineData("=SUM(B1:B5)")] [InlineData("=$B$1+1")] [InlineData("=SUM(A:C)")] [InlineData("=_xlfn.WEBSERVICE(\"x\")")]
    public void Blocks_unsafe_formulas(string formula) =>
        Assert.Throws<PlanException>(() => PlanGuard.Check(new("", [new("B1", formula)])));

    [Fact]
    public void Blocks_oversized_or_overlapping_plans()
    {
        Assert.Throws<PlanException>(() => PlanGuard.Check(new("", [])));
        Assert.Throws<PlanException>(() => PlanGuard.Check(new("", [new("A1:A1001", "x")])));
        Assert.Throws<PlanException>(() => PlanGuard.Check(new("", [new("A1:B2", "x"), new("B2", "y")])));
    }

    [Fact]
    public void Describe_sends_only_an_extract()
    {
        var rows = Enumerable.Range(1, 100).Select(i => new object?[] { $"dòng{i}", new string('x', 90) }).ToArray();
        var text = Grid("A1", rows).Describe();
        Assert.Contains("A1:B100", text);
        Assert.Contains("dòng8", text);
        Assert.Contains("dòng100", text);
        Assert.DoesNotContain("dòng50", text);
        Assert.DoesNotContain(new string('x', 41), text);
    }

    private sealed class FakeSheet : ISheet
    {
        public readonly Dictionary<CellRange, CellContent> Cells = [];
        public readonly List<string> Log = [];
        public string? Locked;
        public int FailAtWrite = -1;
        private int _writes;
        public string? WhyLocked(CellRange range) => Locked;
        public CellContent Read(CellRange cell) => Cells.GetValueOrDefault(cell, new(""));
        public void Write(CellRange range, string content)
        {
            Log.Add("write");
            if (_writes++ == FailAtWrite) throw new InvalidOperationException();
            foreach (var c in range.Cells()) Cells[c] = new(content, IsText: !content.StartsWith('='), IsError: content == "=A1/0");
        }
        public void Restore(CellRange cell, CellContent content) => Cells[cell] = content;
        public string Backup() { Log.Add("backup"); return "b.xlsx"; }
    }

    private static readonly CellRange B1 = new(1, 2), B2 = new(2, 2);
    private static readonly EditPlan Two = new("", [new("B1", "=A1"), new("B2", "mới")]);

    [Fact]
    public void Backs_up_first_then_writes_and_can_undo()
    {
        var sheet = new FakeSheet { Cells = { [B2] = new("0912", IsText: true) } };
        var runner = new PlanRunner(Two, sheet);
        Assert.Equal((1, 0), (runner.Overwrites, sheet.Log.Count));
        Assert.Equal(["B1: ô trống → =A1", "B2: 0912 → mới"], runner.Preview());
        Assert.Empty(runner.Apply().Errors);
        Assert.Equal(["backup", "write", "write"], sheet.Log);
        runner.Undo();
        Assert.Equal((new CellContent(""), new CellContent("0912", IsText: true)), (sheet.Cells[B1], sheet.Cells[B2]));
    }

    [Fact]
    public void Does_nothing_if_sheet_changed_after_preview()
    {
        var sheet = new FakeSheet();
        var runner = new PlanRunner(Two, sheet);
        sheet.Cells[B1] = new("5");
        Assert.Throws<PlanException>(() => runner.Apply());
        Assert.Empty(sheet.Log);
    }

    [Fact]
    public void Rolls_back_when_excel_fails_halfway()
    {
        var sheet = new FakeSheet { Cells = { [B1] = new("5") }, FailAtWrite = 1 };
        Assert.Throws<PlanException>(() => new PlanRunner(Two, sheet).Apply());
        Assert.Equal("5", sheet.Cells[B1].Formula);
    }

    [Fact]
    public void Undo_never_discards_later_work()
    {
        var sheet = new FakeSheet();
        var runner = new PlanRunner(Two, sheet);
        runner.Apply();
        sheet.Cells[B2] = new("người dùng sửa", IsText: true);
        Assert.Throws<PlanException>(runner.Undo);
        Assert.Equal("người dùng sửa", sheet.Cells[B2].Formula);
    }

    [Fact]
    public void Reports_errors_and_locked_sheets()
    {
        Assert.Equal(B1, Assert.Single(new PlanRunner(new("", [new("B1", "=A1/0")]), new FakeSheet()).Apply().Errors));
        Assert.Throws<PlanException>(() => new PlanRunner(Two, new FakeSheet { Locked = "khóa" }));
    }
}
