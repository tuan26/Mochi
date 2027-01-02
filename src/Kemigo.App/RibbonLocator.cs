using System.Text;
using System.Windows;
using System.Windows.Automation;
using Kemigo.Core;
using Condition = System.Windows.Automation.Condition;

namespace Kemigo.App;

internal sealed record ControlSpot(ControlTarget Target, string Name, Rect Rect);

/// <summary>Tìm nút của Excel qua UI Automation: không chụp màn hình, không cần AI.</summary>
internal static class RibbonLocator
{
    private static readonly Condition Clickable = new AndCondition(
        new OrCondition(
            Type(ControlType.Button), Type(ControlType.SplitButton), Type(ControlType.MenuItem),
            Type(ControlType.TabItem), Type(ControlType.CheckBox), Type(ControlType.ListItem)),
        new PropertyCondition(AutomationElement.IsOffscreenProperty, false));

    private static PropertyCondition Type(ControlType t) => new(AutomationElement.ControlTypeProperty, t);

    public static ControlSpot? Find(int excelPid, IReadOnlyList<ControlTarget> targets)
    {
        var windows = ExcelWindows(excelPid);
        foreach (var target in targets)
        {
            var names = target.Names
                .Select(n => (Condition)new PropertyCondition(AutomationElement.NameProperty, n, PropertyConditionFlags.IgnoreCase))
                .ToArray();
            var condition = new AndCondition(Clickable, names.Length == 1 ? names[0] : new OrCondition(names));

            // Ribbon nằm trên lưới ô, nên phần tử cao nhất là ứng viên đúng nếu trùng tên.
            var match = windows
                .SelectMany(w => w.FindAll(TreeScope.Descendants, condition).Cast<AutomationElement>())
                .Select(e => (Element: e, Rect: e.Current.BoundingRectangle))
                .Where(x => !x.Rect.IsEmpty && x.Rect.Width > 0 && x.Rect.Height > 0)
                .OrderBy(x => x.Rect.Top)
                .FirstOrDefault();

            if (match.Element is null) continue;
            // Thẻ đã mở mà vẫn không thấy nút: chỉ vào thẻ lần nữa là vô ích.
            if (match.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var p)
                && match.Element.Current.ControlType == ControlType.TabItem
                && ((SelectionItemPattern)p).Current.IsSelected) return null;
            return new(target, match.Element.Current.Name, match.Rect);
        }
        return null;
    }

    /// <summary>Liệt kê tên nút để bổ sung vào lessons.json cho từng phiên bản và ngôn ngữ Excel.</summary>
    public static string Dump(int excelPid)
    {
        var sb = new StringBuilder("Type\tName\tAutomationId\tClass\n");
        foreach (var e in ExcelWindows(excelPid).SelectMany(w => w.FindAll(TreeScope.Descendants, Clickable).Cast<AutomationElement>()))
        {
            try
            {
                var c = e.Current;
                sb.Append($"{c.ControlType.ProgrammaticName}\t{c.Name}\t{c.AutomationId}\t{c.ClassName}\n");
            }
            catch (ElementNotAvailableException) { }
        }
        return sb.ToString();
    }

    // Menu xổ xuống là cửa sổ riêng cùng tiến trình, nên phải dò mọi cửa sổ của Excel.
    private static List<AutomationElement> ExcelWindows(int pid) =>
        AutomationElement.RootElement
            .FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid))
            .Cast<AutomationElement>().ToList();
}
