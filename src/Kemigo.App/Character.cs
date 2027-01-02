using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kemigo.App;

internal sealed record Shape(string Path, string? Fill, string? Stroke = null);

/// <summary>Nhân vật vẽ bằng vector trong khung 100x100, nên nét ở mọi kích thước.</summary>
internal sealed record Character(string Id, string Label, string DefaultName, Shape[] Shapes)
{
    private const string Eyes = "M31,56 A5,6 0 1 1 41,56 A5,6 0 1 1 31,56 Z M59,56 A5,6 0 1 1 69,56 A5,6 0 1 1 59,56 Z";
    private const string Shine = "M34,53 A2,2 0 1 1 38,53 A2,2 0 1 1 34,53 Z M62,53 A2,2 0 1 1 66,53 A2,2 0 1 1 62,53 Z";
    private const string Cheeks = "M20,68 A6,4 0 1 1 32,68 A6,4 0 1 1 20,68 Z M68,68 A6,4 0 1 1 80,68 A6,4 0 1 1 68,68 Z";
    private const string Head = "M10,60 A40,34 0 1 1 90,60 A40,34 0 1 1 10,60 Z";
    private const string Smile = "M42,70 Q46,75 50,70 Q54,75 58,70";
    private const string Nose = "M46,64 L54,64 L50,69 Z";
    private const string Dark = "#4A3428";

    public static readonly Character[] All =
    [
        new("cat", "Mèo Mướp", "Mướp",
        [
            new("M14,48 L18,8 L46,30 Z M86,48 L82,8 L54,30 Z", "#F6A54B"),
            new("M20,38 L22,18 L37,30 Z M80,38 L78,18 L63,30 Z", "#FFD9C2"),
            new(Head, "#F6A54B"),
            new("M50,27 L50,39 M41,29 L43,38 M59,29 L57,38", null, "#D97F22"),
            new(Eyes, Dark), new(Shine, "#FFFFFF"), new(Cheeks, "#F58B6B"), new(Nose, "#D9534F"), new(Smile, null, Dark),
            new("M4,60 L20,62 M5,72 L20,69 M96,60 L80,62 M95,72 L80,69", null, Dark),
        ]),
        new("dog", "Chó", "Kemigo",
        [
            new(Head, "#E9C08C"),
            new("M24,30 C4,22 0,50 6,70 C10,80 20,74 22,60 C23,48 26,40 34,32 Z M76,30 C96,22 100,50 94,70 C90,80 80,74 78,60 C77,48 74,40 66,32 Z", "#9A6237"),
            new("M32,72 A18,14 0 1 1 68,72 A18,14 0 1 1 32,72 Z", "#FFF4E3"),
            new(Eyes, Dark), new(Shine, "#FFFFFF"),
            new("M44,65 A6,4 0 1 1 56,65 A6,4 0 1 1 44,65 Z", Dark),
            new("M45,76 L55,76 L55,81 A5,5 0 0 1 45,81 Z", "#F0787A"),
            new("M42,72 Q46,78 50,72 Q54,78 58,72", null, Dark),
        ]),
        new("rabbit", "Thỏ", "Kemigo",
        [
            new("M26,40 C14,20 18,0 28,0 C40,0 44,20 42,38 Z M74,40 C86,20 82,0 72,0 C60,0 56,20 58,38 Z", "#F3EEF2"),
            new("M29,34 C22,20 24,7 29,7 C35,7 38,20 37,34 Z M71,34 C78,20 76,7 71,7 C65,7 62,20 63,34 Z", "#F9B8C6"),
            new(Head, "#F3EEF2"),
            new(Eyes, Dark), new(Shine, "#FFFFFF"), new(Cheeks, "#F9B8C6"), new(Nose, "#E8788E"), new(Smile, null, Dark),
        ]),
        new("robot", "Robot", "Kemigo",
        [
            new("M50,22 L50,10", null, "#5B7C99"),
            new("M44,8 A6,6 0 1 1 56,8 A6,6 0 1 1 44,8 Z", "#FFB74A"),
            new("M4,50 L14,50 L14,72 L4,72 Z M86,50 L96,50 L96,72 L86,72 Z", "#5B7C99"),
            new("M24,22 L76,22 A14,14 0 0 1 90,36 L90,80 A14,14 0 0 1 76,94 L24,94 A14,14 0 0 1 10,80 L10,36 A14,14 0 0 1 24,22 Z", "#8FB6D6"),
            new("M28,36 L72,36 A8,8 0 0 1 80,44 L80,74 A8,8 0 0 1 72,82 L28,82 A8,8 0 0 1 20,74 L20,44 A8,8 0 0 1 28,36 Z", "#22384D"),
            new(Eyes, "#7CF0E0"), new("M40,71 Q50,78 60,71", null, "#7CF0E0"),
        ]),
    ];

    public static Character ById(string id) => All.FirstOrDefault(c => c.Id == id) ?? All[0];

    public ImageSource ToImage()
    {
        var group = new DrawingGroup();
        // Khung trong suốt cố định để mọi nhân vật cùng tỷ lệ.
        group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 100, 100))));
        foreach (var s in Shapes)
        {
            var pen = s.Stroke is null ? null
                : new Pen(Brush(s.Stroke), 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            group.Children.Add(new GeometryDrawing(s.Fill is null ? null : Brush(s.Fill), pen, Geometry.Parse(s.Path)));
        }
        group.ClipGeometry = new RectangleGeometry(new Rect(0, 0, 100, 100));
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    /// <summary>Biểu tượng cho khay hệ thống. Người gọi chịu trách nhiệm giải phóng handle.</summary>
    public nint ToIconHandle()
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen()) context.DrawImage(ToImage(), new Rect(0, 0, 32, 32));
        var target = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(target) } };
        using var stream = new System.IO.MemoryStream();
        encoder.Save(stream);
        stream.Position = 0;
        using var bitmap = new System.Drawing.Bitmap(stream);
        return bitmap.GetHicon();
    }

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
}
