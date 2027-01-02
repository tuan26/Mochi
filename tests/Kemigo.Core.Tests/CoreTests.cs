using Kemigo.Core;
using Xunit;

namespace Kemigo.Core.Tests;

public class CoreTests
{
    private static readonly IReadOnlyList<Lesson> Lessons = LessonLibrary.Load();
    private static LessonSession Start(string id) => new(Lessons.Single(l => l.Id == id));
    private static ExcelState Ready => new(ExcelStatus.Ready) { Sheet = "S", ActiveCell = "A1", ActiveCellEmpty = true };
    private static ExcelState Busy => new(ExcelStatus.Busy);

    [Theory]
    [InlineData("Làm sao tính tổng cột tiền?", "sum")]
    [InlineData("lam sao tinh tong", "sum")]
    [InlineData("TÍNH TỔNG giúp tôi", "sum")]
    [InlineData("Tôi muốn lọc dữ liệu theo tên", "filter")]
    [InlineData("co dinh tieu de", "freeze")]
    [InlineData("bôi đậm dòng đầu", "bold-header")]
    [InlineData("ô này không hiện hết chữ", "wrap")]
    public void Finds_lesson(string question, string id) =>
        Assert.Equal(id, LessonMatcher.Find(question, Lessons)?.Id);

    [Theory]
    [InlineData("")]
    [InlineData("vẽ biểu đồ doanh thu")]
    [InlineData("thời tiết hôm nay")]
    [InlineData("tính tông màu")]
    public void Does_not_guess(string question) => Assert.Null(LessonMatcher.Find(question, Lessons));

    [Fact]
    public void Lessons_are_well_formed()
    {
        Assert.Equal(Lessons.Count, Lessons.Select(l => l.Id).Distinct().Count());
        Assert.All(Lessons, l =>
        {
            Assert.NotEmpty(l.Steps);
            Assert.All(l.Phrases, p => Assert.Equal(l.Id, LessonMatcher.Find(p, Lessons)?.Id));
            Assert.All(l.Steps.SelectMany(s => s.Controls), c => Assert.NotEmpty(c.Names));
        });
    }

    [Fact]
    public void Sum_runs_to_the_end_after_enter_moves_the_cell()
    {
        var s = Start("sum");
        s.Update(Ready);
        Assert.Equal(0, s.Index);
        s.Update(Ready with { ActiveCell = "B9", NumberAbove = true });
        Assert.Equal((1, "B9"), (s.Index, s.WatchedCell));
        s.Update(Busy);
        Assert.Equal(2, s.Index);
        s.Update(Ready with { ActiveCell = "B10", NumberAbove = true, WatchedFormula = "=SUM(B2:B8)" });
        Assert.True(s.Finished);
        Assert.Equal("B9", s.WatchedCell);
    }

    [Fact]
    public void Sum_goes_back_when_user_cancels()
    {
        var s = Start("sum");
        var atCell = Ready with { ActiveCell = "B9", NumberAbove = true };
        s.Update(atCell);
        s.Update(Busy);
        s.Update(atCell);
        Assert.Equal(1, s.Index);
    }

    [Fact]
    public void Sum_follows_the_user_to_another_column()
    {
        var s = Start("sum");
        s.Update(Ready with { ActiveCell = "B9", NumberAbove = true });
        s.Update(Ready with { ActiveCell = "C9", NumberAbove = true });
        Assert.Equal("C9", s.WatchedCell);
    }

    [Fact]
    public void Busy_never_completes_other_lessons()
    {
        foreach (var l in Lessons.Where(l => l.Id != "sum"))
        {
            var s = new LessonSession(l);
            s.Update(Busy);
            Assert.Equal(0, s.Index);
        }
    }

    [Fact]
    public void Bold_elsewhere_does_not_count_as_header()
    {
        var s = Start("bold-header");
        s.Update(Ready with { HeaderRowSelected = true });
        s.Update(Ready with { Bold = true });
        Assert.Equal(1, s.Index);
        s.Update(Ready with { HeaderRowSelected = true, Bold = true });
        Assert.True(s.Finished);
    }

    [Theory]
    [InlineData("filter")]
    [InlineData("wrap")]
    [InlineData("freeze")]
    public void Finishes_when_excel_shows_the_result(string id)
    {
        var s = Start(id);
        s.Update(Ready);
        Assert.False(s.Finished);
        s.Update(Ready with { ActiveCellEmpty = false, FilterOn = true, Wrapped = true, PanesFrozen = true });
        Assert.True(s.Finished);
    }

    [Fact]
    public void Closed_excel_does_not_advance()
    {
        var s = Start("freeze");
        Assert.False(s.Update(new(ExcelStatus.NotRunning) { PanesFrozen = true }));
    }
}
