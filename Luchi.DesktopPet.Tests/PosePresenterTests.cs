using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Luchi.DesktopPet;

namespace Luchi.DesktopPet.Tests;

public class PosePresenterTests
{
    private static void OnSta(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Application).TypeHandle);
                test();
            }
            catch (Exception e) { failure = ExceptionDispatchInfo.Capture(e); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    [Theory]
    [InlineData(false, false, 0.75, 1)]
    [InlineData(false, true, 2, 1.5)]
    [InlineData(true, false, 1, 2)]
    [InlineData(true, true, 1.25, 1.5)]
    public void MapsContactAndAnatomy(bool lying, bool mirror, double size, double dpi) => OnSta(() =>
    {
        var metrics = lying ? PoseMetrics.SleepLying : PoseMetrics.SitRest;
        var sprite = PetSpriteFactory.CreatePose(metrics, mirror);
        Assert.Equal(new Point(140, 270), metrics.ToCanvas(new Point(lying ? 567.5 : 577.5, 1310)));
        Assert.Equal(250, (metrics.ToCanvas(new Point(0, 1293)) - metrics.ToCanvas(new Point())).Y, 9);

        // WPF's GetPosition(image) inverts the visual's screen offset and layout/DPI scale.
        Matrix localToScreen = new(size * dpi, 0, 0, size * dpi, -1300, 70);
        TouchZone? Sample(int x, int y)
        {
            Point local = metrics.ToCanvas(new Point(x + 0.5, y + 0.5));
            if (mirror) local.X = 280 - local.X;
            var physical = localToScreen.Transform(local);
            var inverse = localToScreen;
            inverse.Invert();
            return sprite.Hit(inverse.Transform(physical));
        }
        Assert.Equal(TouchZone.Head, lying ? Sample(480, 970) : Sample(580, 560));
        Assert.Equal(TouchZone.Body, lying ? Sample(895, 1025) : Sample(600, 1100));
        Assert.Null(Sample(15, 15));
        Assert.Null(lying ? Sample(740, 720) : Sample(300, 750));
        if (lying) Assert.Null(Sample(780, 769)); // Visible Z belongs to the decoration HWND.
    });

    [Theory]
    [InlineData("stargaze", 575, 330, 720, 388, 960, 1000)]
    [InlineData("stargaze", 575, 330, 1080, 300, 960, 1000)]
    [InlineData("stargaze", 575, 330, 796, 1200, 960, 1000)]
    [InlineData("stargaze", 575, 330, 1000, 210, 960, 1000)]
    [InlineData("hug-chick", 575, 330, 410, 405, 960, 1000)]
    [InlineData("sit-rest", 580, 560, 600, 1100, 300, 750)]
    [InlineData("prone-rest", 480, 970, 1015, 765, 100, 200)]
    [InlineData("dragged", 590, 330, 590, 750, 631, 1310)]
    [InlineData("sleepy-sit", 590, 630, 590, 1020, 855, 432)]
    [InlineData("sleep-lying", 480, 970, 895, 1025, 780, 769)]
    public void RenderedSilhouetteMatchesInputAtEverySizeAndDpi(string pose, int headX, int headY,
        int bodyX, int bodyY, int emptyX, int emptyY) => OnSta(() =>
    {
        var metrics = pose switch
        {
            "stargaze" => PoseMetrics.Stargaze,
            "hug-chick" => PoseMetrics.HugChick,
            "sit-rest" => PoseMetrics.SitRest,
            "prone-rest" => PoseMetrics.ProneRest,
            "dragged" => PoseMetrics.Dragged,
            "sleepy-sit" => PoseMetrics.SleepySit,
            "sleep-lying" => PoseMetrics.SleepLying,
            _ => throw new ArgumentOutOfRangeException(nameof(pose))
        };
        var sprite = PetSpriteFactory.CreatePose(metrics);
        Assert.Equal(TouchZone.Head, sprite.Hit(metrics.ToCanvas(new Point(headX, headY))));
        Assert.Equal(TouchZone.Body, sprite.Hit(metrics.ToCanvas(new Point(bodyX, bodyY))));
        foreach (double size in Enum.GetValues<PetSize>().Select(PetSizing.Factor))
        foreach (double dpi in new[] { 96d, 144d, 192d })
        {
            var drawing = new DrawingVisual();
            using (var context = drawing.RenderOpen())
                context.DrawImage(sprite.Body, new Rect(0, 0, 280 * size, 280 * size));
            double pixelsPerUnit = size * dpi / 96;
            int width = (int)Math.Ceiling(280 * pixelsPerUnit);
            var target = new System.Windows.Media.Imaging.RenderTargetBitmap(width, width, dpi, dpi, PixelFormats.Pbgra32);
            target.Render(drawing);
            void CheckPixel(int x, int y, bool visible)
            {
                var point = metrics.ToCanvas(new Point(x, y));
                var pixel = new Int32Rect((int)(point.X * pixelsPerUnit), (int)(point.Y * pixelsPerUnit), 1, 1);
                var color = new byte[4];
                target.CopyPixels(pixel, color, 4, 0);
                Assert.Equal(visible, color[3] != 0);
                Assert.Equal(visible, sprite.Hit(point).HasValue);
            }
            CheckPixel(headX, headY, true);
            CheckPixel(bodyX, bodyY, true);
            CheckPixel(emptyX, emptyY, false);
        }
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ProneAndSleepySitHaveDistinctHeadAndBody(bool sitting, bool mirrored) => OnSta(() =>
    {
        var metrics = sitting ? PoseMetrics.SleepySit : PoseMetrics.ProneRest;
        var sprite = PetSpriteFactory.CreatePose(metrics, mirrored);
        TouchZone? Hit(double x, double y)
        {
            var point = metrics.ToCanvas(new Point(x, y));
            if (mirrored) point.X = 280 - point.X;
            return sprite.Hit(point);
        }
        Assert.Equal(TouchZone.Head, sitting ? Hit(590, 630) : Hit(480, 970));
        Assert.Equal(TouchZone.Body, sitting ? Hit(590, 1020) : Hit(1015, 765));
        Assert.Null(Hit(15, 15));
        if (sitting) Assert.Null(Hit(857, 432));
        Assert.Equal(new Point(140, 270), metrics.ToCanvas(new Point(sitting ? 585 : 583.5, 1310)));
    });

    [Fact]
    public void DraggedPoseUsesVirtualGroundAndRealShoeLift() => OnSta(() =>
    {
        var metrics = PoseMetrics.Dragged;
        var sprite = PetSpriteFactory.CreatePose(metrics);
        Assert.Equal(new Point(140, 270), metrics.ToCanvas(new Point(631, 1310)));
        var tip = metrics.ToCanvas(new Point(631, 1215));
        Assert.Equal(95 * (250d / 1293), 270 - tip.Y, 9);
        Assert.Equal(TouchZone.Body, sprite.Hit(tip));
        Assert.Null(sprite.Hit(new Point(140, 270)));
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutFadesWakeKeepsTheSameFrameDeadlines(bool disabledAtStart) => OnSta(() =>
    {
        var owner = new Window();
        var image = new Image();
        using var presenter = new PosePresenter(owner, image);
        var start = image.Source = new DrawingImage();
        var sit = new DrawingImage();
        var stand = new DrawingImage();
        presenter.FadesEnabled = !disabledAtStart;
        presenter.Transition(new PoseStep(sit, SleepPhases.WakeFade, SleepPhases.WakeHold),
            new PoseStep(stand, SleepPhases.WakeFade, TimeSpan.Zero));
        presenter.FadesEnabled = false;
        foreach (int ms in new[] { 0, 59, 60, 120, 279, 280, 339, 340, 400 })
        {
            presenter.Advance(TimeSpan.FromMilliseconds(ms));
            Assert.Same(ms < 60 ? start : ms < 340 ? sit : stand, image.Source);
        }
        owner.Close();
    });

    [Fact]
    public void NewActionOwnsItsDialogueBeforeItsHitRegionTakesOver() => OnSta(() =>
    {
        var owner = new Window();
        var image = new Image();
        using var presenter = new PosePresenter(owner, image);
        var sit = image.Source = presenter.Load(PoseMetrics.SitRest);
        var hug = presenter.Load(PoseMetrics.HugChick);
        presenter.Show(hug);
        Assert.Same(PoseMetrics.HugChick, presenter.TargetPose?.Metrics);
        Assert.Same(PoseMetrics.SitRest, presenter.CurrentPose?.Metrics);
        presenter.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Same(PoseMetrics.HugChick, presenter.CurrentPose?.Metrics);
        var halfway = image.Source;
        presenter.Show(hug);
        Assert.Same(halfway, image.Source);
        presenter.Show(sit);
        var layers = (DrawingGroup)((DrawingImage)image.Source).Drawing;
        var previous = (DrawingGroup)layers.Children[0];
        Assert.Same(halfway, ((ImageDrawing)previous.Children[0]).ImageSource);
        presenter.Advance(MotionSettings.PoseFade);
        Assert.Same(sit, image.Source);
        owner.Close();
    });

    [Theory]
    [InlineData(0)]
    [InlineData(25)]
    [InlineData(50)]
    [InlineData(75)]
    [InlineData(99)]
    public void OrdinaryFadeKeepsSharedPixelsBrightAndCanStopImmediately(int milliseconds) => OnSta(() =>
    {
        var owner = new Window();
        var image = new Image { Source = new DrawingImage() };
        using var presenter = new PosePresenter(owner, image);
        var next = new DrawingImage();
        presenter.Show(next);
        presenter.Advance(TimeSpan.FromMilliseconds(milliseconds));
        var layers = (DrawingGroup)((DrawingImage)image.Source).Drawing;
        double first = ((DrawingGroup)layers.Children[0]).Opacity;
        double second = ((DrawingGroup)layers.Children[1]).Opacity;
        Assert.InRange(second + first * (1 - second), 0.93, 1);
        presenter.FadesEnabled = false;
        Assert.Same(next, image.Source);
        var final = new DrawingImage();
        presenter.Show(final);
        presenter.Advance(TimeSpan.FromSeconds(1));
        Assert.Same(final, image.Source);
        owner.Close();
    });

    [Fact]
    public void LargeHeadShiftLimitsTheDoubleImageToTheMiddleOfTheFade() => OnSta(() =>
    {
        var owner = new Window();
        var image = new Image { Source = new DrawingImage() };
        using var presenter = new PosePresenter(owner, image);
        presenter.Show(presenter.Load(PoseMetrics.ProneRest));
        var layers = (DrawingGroup)((DrawingImage)image.Source).Drawing;
        presenter.Advance(TimeSpan.FromMilliseconds(25));
        Assert.Equal(0, ((DrawingGroup)layers.Children[1]).Opacity);
        presenter.Advance(TimeSpan.FromMilliseconds(50));
        foreach (DrawingGroup layer in layers.Children)
            Assert.InRange(layer.Opacity, 0.3, 0.4);
        presenter.Advance(TimeSpan.FromMilliseconds(75));
        Assert.Equal(0, ((DrawingGroup)layers.Children[0]).Opacity);
        owner.Close();
    });

    [Fact]
    public void RapidReplacementsKeepDepthBoundedAndCannotOverwriteDirectFrames() => OnSta(() =>
    {
        var owner = new Window();
        var image = new Image { Source = new DrawingImage() };
        using var presenter = new PosePresenter(owner, image);
        for (int i = 0; i < 20; i++)
        {
            presenter.Show(new DrawingImage());
            presenter.Advance(TimeSpan.FromMilliseconds(25));
            int depth = 0;
            var source = image.Source;
            while (source is DrawingImage { Drawing: DrawingGroup layers })
            {
                var first = (DrawingGroup)layers.Children[0];
                source = ((ImageDrawing)first.Children[0]).ImageSource;
                depth++;
            }
            Assert.InRange(depth, 1, 3);
        }
        var dragged = new DrawingImage();
        presenter.Show(dragged, immediate: true);
        presenter.Advance(TimeSpan.FromSeconds(1));
        Assert.Same(dragged, image.Source);
        owner.Close();
    });

    [Fact]
    public void FadeKeepsOneDeadlineAndCancelsOnReplacement() => OnSta(() =>
    {
        var image = new Image();
        var owner = new Window();
        using var presenter = new PosePresenter(owner, image);
        var start = presenter.Load(PoseMetrics.SleepLying);
        var middle = presenter.Load(PoseMetrics.SitRest);
        var end = new DrawingImage();
        var fade = TimeSpan.FromMilliseconds(120);
        image.Source = start;
        PoseStep[] steps = [new(middle, fade, TimeSpan.FromMilliseconds(160)), new(end, fade, TimeSpan.Zero)];
        presenter.Transition(steps);
        presenter.Advance(TimeSpan.FromMilliseconds(59));
        Assert.Equal(PoseMetrics.SleepLying, presenter.CurrentPose?.Metrics);
        foreach (int ms in new[] { 60, 120, 279, 280, 339 })
        {
            presenter.Advance(TimeSpan.FromMilliseconds(ms));
            Assert.Equal(PoseMetrics.SitRest, presenter.CurrentPose?.Metrics);
        }
        presenter.Advance(TimeSpan.FromMilliseconds(340));
        var layers = (DrawingGroup)((DrawingImage)image.Source).Drawing;
        Assert.InRange(((DrawingGroup)layers.Children[0]).Opacity, 0.16, 0.17);
        Assert.InRange(((DrawingGroup)layers.Children[1]).Opacity, 0.16, 0.17);
        presenter.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Same(end, image.Source);
        image.Source = start;
        presenter.Transition(steps);
        presenter.Advance(TimeSpan.FromMilliseconds(65));
        presenter.Cancel();
        presenter.Advance(TimeSpan.FromSeconds(8));
        Assert.Same(middle, image.Source);
        presenter.Transition(steps);
        image.Source = start;
        presenter.Advance(TimeSpan.FromSeconds(8));
        Assert.Same(start, image.Source);
        presenter.Transition(steps);
        presenter.Advance(TimeSpan.FromMilliseconds(61));
        var interrupted = image.Source;
        presenter.Transition(new PoseStep(end, fade, TimeSpan.Zero));
        var blend = (DrawingGroup)((DrawingImage)image.Source).Drawing;
        var firstLayer = (DrawingGroup)blend.Children[0];
        Assert.Same(interrupted, ((ImageDrawing)firstLayer.Children[0]).ImageSource);
        Assert.Equal(PoseMetrics.SitRest, presenter.CurrentPose?.Metrics);
        presenter.Advance(fade);
        Assert.Same(end, image.Source);
        owner.Close();
    });
}
