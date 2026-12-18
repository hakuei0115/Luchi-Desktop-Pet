using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luchi.DesktopPet;

// Source pixels describe anatomy and contact independently of the character's displayed height.
internal sealed record PoseMetrics(string Asset, int Width, int Height, Point Contact,
    IReadOnlyList<Point> Head, Rect Decoration)
{
    internal const double TargetStandingHeight = 250;
    internal const double StandingHeadTop = 21;
    internal static readonly Point StandingFoot = new(580, 1314);
    internal static readonly double StandingScale = TargetStandingHeight / (StandingFoot.Y - StandingHeadTop);
    internal static readonly Point CanvasContact = new(140, 270);

    // Polygons trace the skull, bangs and cheeks, excluding trailing hair and hands.
    // The concave right edge follows the eyepiece where it crosses her face.
    internal static readonly PoseMetrics Stargaze = new("luchi-stargaze", 1186, 1327,
        new(521, 1310), [new(248, 346), new(256, 230), new(310, 133), new(409, 59),
        new(512, 32), new(617, 53), new(704, 111), new(764, 203), new(793, 310),
        new(780, 345), new(720, 346), new(686, 355), new(669, 373), new(668, 409),
        new(722, 427), new(706, 458), new(651, 500), new(593, 513), new(519, 503),
        new(439, 465), new(371, 424), new(300, 397)], Rect.Empty);

    internal static readonly PoseMetrics HugChick = new("luchi-hug-chick", 1186, 1327,
        new(603, 1310), [new(312, 374), new(327, 241), new(401, 107), new(504, 34),
        new(587, 10), new(694, 32), new(779, 111), new(840, 238), new(819, 371),
        new(754, 443), new(670, 486), new(586, 498), new(536, 475), new(480, 434),
        new(444, 421), new(438, 396), new(407, 385), new(401, 390), new(377, 374)], Rect.Empty);

    internal static readonly PoseMetrics SitRest = new("luchi-sit-rest", 1186, 1327,
        new(577.5, 1310), [new(304, 599), new(365, 437), new(469, 349), new(583, 319),
        new(707, 343), new(801, 428), new(873, 599), new(849, 704), new(749, 786),
        new(593, 815), new(465, 785), new(362, 712)], Rect.Empty);

    internal static readonly PoseMetrics SleepLying = new("luchi-sleep-lying", 1186, 1327,
        new(567.5, 1310), [new(180, 961), new(237, 803), new(334, 686), new(449, 642),
        new(547, 645), new(644, 700), new(730, 832), new(776, 963), new(724, 1037),
        new(618, 1093), new(489, 1128), new(369, 1121), new(273, 1080)], new(750, 755, 62, 57));

    internal static readonly PoseMetrics ProneRest = new("luchi-prone-rest", 1186, 1327,
        new(583.5, 1310), [new(171, 914), new(242, 778), new(341, 681), new(442, 638), new(540, 634),
        new(644, 687), new(728, 794), new(786, 937), new(748, 1022), new(641, 1086),
        new(505, 1126), new(368, 1122), new(249, 1060), new(189, 991)], Rect.Empty);

    internal static readonly PoseMetrics Dragged = new("luchi-dragged", 1186, 1327,
        new(631, 1310), [new(273, 283), new(344, 136), new(449, 52), new(557, 24), new(662, 32),
        new(775, 94), new(850, 213), new(884, 323), new(831, 427), new(735, 487),
        new(592, 516), new(466, 491), new(361, 432), new(297, 354)], Rect.Empty);

    internal static readonly Point DragPivot = Dragged.ToCanvas(Dragged.Head.MinBy(point => point.Y));

    // 站睡沿用原來的 26 → 1307 高度。只取右上三個 Z，下面的兩個小泡留在本體。
    internal static readonly PoseMetrics SleepStanding = new("luchi-sleepy-1", 1186, 1327,
        new(615, 1307), [new(300, 340), new(384, 115), new(575, 26), new(760, 90),
        new(876, 325), new(794, 464), new(660, 528), new(455, 503)], new(924, 165, 151, 157))
        { Scale = TargetStandingHeight / (1307 - 26) };

    internal static readonly PoseMetrics SleepySit = new("luchi-sleepy-sit", 1186, 1327,
        new(585, 1310), [new(302, 591), new(365, 446), new(453, 366), new(543, 331), new(650, 324),
        new(756, 367), new(842, 482), new(899, 620), new(874, 719), new(769, 781),
        new(642, 820), new(500, 803), new(391, 750), new(323, 680)], new(835, 423, 42, 40));

    internal double Scale { get; private init; } = StandingScale;
    internal Point ToCanvas(Point source) => CanvasContact + (source - Contact) * Scale;
    internal Point ToSource(Point canvas) => Contact + (canvas - CanvasContact) / Scale;

    internal bool IsHead(Point point)
    {
        bool inside = false;
        for (int i = 0, j = Head.Count - 1; i < Head.Count; j = i++)
        {
            Point a = Head[i], b = Head[j];
            if ((a.Y > point.Y) != (b.Y > point.Y) &&
                point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }
}

internal sealed class PoseSprite
{
    internal PoseSprite(PoseMetrics metrics, BitmapSource bitmap, bool mirror)
    {
        Metrics = metrics;
        _mirror = mirror;
        var pixels = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        int width = metrics.Width, height = metrics.Height;
        var row = new byte[width * 4];
        _solid = new System.Collections.BitArray(width * height);
        for (int y = 0; y < height; y++)
        {
            pixels.CopyPixels(new Int32Rect(0, y, width, 1), row, row.Length, 0);
            for (int x = 0; x < width; x++)
                _solid[y * width + x] = row[4 * x + 3] != 0;
        }
        Rect bounds = new(metrics.ToCanvas(new Point()), new Size(width * metrics.Scale, height * metrics.Scale));
        var canvas = new RectangleGeometry(new Rect(0, 0, 280, 280));
        Geometry bodyClip = canvas;
        if (!metrics.Decoration.IsEmpty)
        {
            var mark = new RectangleGeometry(new Rect(metrics.ToCanvas(metrics.Decoration.TopLeft),
                metrics.ToCanvas(metrics.Decoration.BottomRight)));
            Decoration = PetSpriteFactory.Draw(bitmap, bounds, mark, mirror);
            bodyClip = new CombinedGeometry(GeometryCombineMode.Exclude, canvas, mark);
        }
        Body = PetSpriteFactory.Draw(bitmap, bounds, bodyClip, mirror);
    }

    private readonly System.Collections.BitArray _solid;
    private readonly bool _mirror;
    internal PoseMetrics Metrics { get; }
    internal ImageSource Body { get; }
    internal ImageSource? Decoration { get; }

    internal TouchZone? Hit(Point canvas)
    {
        if (_mirror)
            canvas.X = 280 - canvas.X;
        var p = Metrics.ToSource(canvas);
        if (p.X < 0 || p.Y < 0 || p.X >= Metrics.Width || p.Y >= Metrics.Height ||
            Metrics.Decoration.Contains(p) || !_solid[(int)p.Y * Metrics.Width + (int)p.X])
            return null;
        return Metrics.IsHead(p) ? TouchZone.Head : TouchZone.Body;
    }
}
