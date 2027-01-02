using System.Globalization;
using System.Text;

namespace Kemigo.Core;

/// <summary>Tìm bài học ngay trên máy, không gọi AI nên không tốn tiền.</summary>
public static class LessonMatcher
{
    public static Lesson? Find(string question, IReadOnlyList<Lesson> lessons)
    {
        var exact = Normalize(question, keepMarks: true);
        // Người dùng gõ có dấu thì so có dấu ("tổng" khác "tông"); gõ không dấu mới bỏ dấu cả hai bên.
        var hasMarks = exact != Normalize(question, keepMarks: false);
        var text = $" {exact} ";

        var best = lessons
            .Select(l => (Lesson: l, Score: l.Phrases
                .Select(p => Normalize(p, hasMarks))
                .Where(p => text.Contains($" {p} "))
                .Select(p => p.Length).DefaultIfEmpty(0).Max()))
            .OrderByDescending(x => x.Score)
            .ToList();

        if (best.Count == 0 || best[0].Score == 0) return null;
        // Hai bài khớp ngang nhau: không đoán bừa.
        return best.Count > 1 && best[1].Score == best[0].Score ? null : best[0].Lesson;
    }

    internal static string Normalize(string value, bool keepMarks)
    {
        var source = value.ToLowerInvariant().Normalize(keepMarks ? NormalizationForm.FormC : NormalizationForm.FormD);
        var sb = new StringBuilder(source.Length);
        foreach (var c in source)
        {
            if (!keepMarks && CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) sb.Append(!keepMarks && c == 'đ' ? 'd' : c);
            else sb.Append(' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
