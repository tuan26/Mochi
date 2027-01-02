using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kemigo.Core;

/// <summary>Vùng trên bảng tính cần chỉ cho người dùng.</summary>
public enum CellTarget { SumCell, FirstDataCell, HeaderRow }

/// <summary>Điều kiện cho biết một bước đã xong, chấm bằng trạng thái thật của Excel.</summary>
public enum StepCheck
{
    ReadyToSum, SumStarted, SumEntered, InsideData, HeaderSelected,
    FilterOn, PanesFrozen, HeaderBold, TextWrapped,
}

/// <summary>Một nút trên ribbon. Tên phải khớp chính xác: thà không chỉ còn hơn chỉ sai.</summary>
public sealed record ControlTarget(IReadOnlyList<string> Names, string? Hint = null);

public sealed record Step
{
    public required string Text { get; init; }
    /// <summary>Lý do làm bước này, để người dùng hiểu chứ không chỉ bấm theo.</summary>
    public required string Why { get; init; }
    public required StepCheck Done { get; init; }
    public CellTarget? Cell { get; init; }
    /// <summary>Xếp từ cụ thể nhất: mục trong menu trước, rồi nút mở menu, cuối cùng là thẻ ribbon.</summary>
    public IReadOnlyList<ControlTarget> Controls { get; init; } = [];
}

public sealed record Lesson
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required IReadOnlyList<string> Phrases { get; init; }
    public required IReadOnlyList<Step> Steps { get; init; }
}

public static class LessonLibrary
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static IReadOnlyList<Lesson> Load()
    {
        using var stream = typeof(LessonLibrary).Assembly.GetManifestResourceStream("lessons.json")!;
        return JsonSerializer.Deserialize<List<Lesson>>(stream, Options)!;
    }
}
