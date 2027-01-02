using System.Text.RegularExpressions;

namespace Kemigo.Core;

/// <summary>Phát hiện thông tin không nên gửi cho AI. Chạy trên máy; chỉ là lưới an toàn, không bắt được mọi trường hợp.</summary>
public static partial class SensitiveData
{
    /// <returns>Tên các loại thông tin tìm thấy, không kèm nội dung.</returns>
    public static IReadOnlyList<string> Find(string text)
    {
        var found = new List<string>();
        if (Secret().IsMatch(text)) found.Add("mật khẩu hoặc mã xác thực");
        if (Card().Matches(text).Any(m => IsCard(m.Value))) found.Add("số thẻ ngân hàng");
        if (CitizenId().IsMatch(text)) found.Add("số căn cước");
        if (Phone().IsMatch(text)) found.Add("số điện thoại");
        if (Email().IsMatch(text)) found.Add("địa chỉ email");
        return found;
    }

    private static bool IsCard(string value)
    {
        var digits = value.Where(char.IsAsciiDigit).Select(c => c - '0').ToArray();
        if (digits.Length is < 13 or > 19 || digits.All(d => d == digits[0])) return false;
        // Luhn: loại phần lớn dãy số dài không phải số thẻ.
        var sum = digits.Reverse().Select((d, i) => i % 2 == 0 ? d : d * 2 > 9 ? d * 2 - 9 : d * 2).Sum();
        return sum % 10 == 0;
    }

    // Cần có giá trị đi kèm: "mật khẩu là abc123" thì cảnh báo, "quên mật khẩu thì làm sao" thì không.
    [GeneratedRegex(@"(?<!\w)(mật khẩu|mat khau|password|pass|otp|mã pin|ma pin|cvv)(?!\w)[^\n:=]{0,25}?(?:\s(?:là|la|is)\s|\s*[:=])\s*\S*\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Secret();
    [GeneratedRegex(@"(?<![\d.,])\d(?:[ -]?\d){12,18}(?![\d.,]*\d)")] private static partial Regex Card();
    [GeneratedRegex(@"(?<!\d)0\d{11}(?!\d)")] private static partial Regex CitizenId();
    [GeneratedRegex(@"(?<!\d)(?:\+84|0)[35789](?:[ .]?\d){8}(?!\d)")] private static partial Regex Phone();
    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.\w+")] private static partial Regex Email();
}
