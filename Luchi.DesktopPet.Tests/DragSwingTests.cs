using System.Windows;
using System.Windows.Media;

namespace Luchi.DesktopPet.Tests;

public class DragSwingTests
{
    [Theory]
    [InlineData(1, 8)]
    [InlineData(1.5, 16)]
    [InlineData(2, 32)]
    public void MatchingLogicalSpeedsGiveTheSameAngle(double dpi, int step)
    {
        var swing = new DragSwing();
        var reference = new DragSwing();
        for (int t = 0; t <= 160; t += step)
            swing.Move(-1600 + (int)(t * 0.5 * dpi), dpi, t);
        for (int t = 0; t <= 160; t += 8)
            reference.Move(t / 2, 1, t);
        Assert.InRange(swing.Angle, 1, 2);
        Assert.Equal(reference.Angle, swing.Angle, 8);
    }

    [Fact]
    public void ReversalsAndGapsCannotExceedLimitOrLeaveAStuckTilt()
    {
        var swing = new DragSwing();
        for (int i = 0; i < 100; i++)
        {
            swing.Move((i < 50 ? i : 100 - i) * 50, 1, i * 16);
            Assert.InRange(swing.Angle, -3, 3);
            if (i == 49)
                Assert.True(swing.Angle > 2);
        }
        Assert.True(swing.Angle < -2);
        swing.Coast(3000);
        Assert.False(swing.Moving);
        swing.Move(-2000, 2, 3100);
        Assert.False(swing.Moving);
    }

    [Fact]
    public void ReleaseReturnsWithinTheDeadline()
    {
        Assert.Equal(-3, DragSwing.Returning(-3, 0));
        Assert.Equal(-0.75, DragSwing.Returning(-3, 90));
        Assert.Equal(0, DragSwing.Returning(-3, 180));
        Assert.Equal(0, DragSwing.Returning(3, 400));
    }

    [Theory]
    [InlineData(-3, 0.75, 1)]
    [InlineData(3, 1, 1.5)]
    [InlineData(-3, 2, 2)]
    public void RotatedImageLocalCoordinatesMatchTheActualHitMask(double degrees, double size, double dpi)
        => WpfTest.OnSta(() =>
    {
        var sprite = PetSpriteFactory.CreatePose(PoseMetrics.Dragged);
        var pivot = PoseMetrics.DragPivot;
        var rotation = new RotateTransform(degrees, pivot.X, pivot.Y);
        Assert.True((rotation.Transform(pivot) - pivot).Length < 1e-8);
        var parent = new System.Windows.Controls.Grid();
        var image = new System.Windows.Controls.Image { Source = sprite.Body, RenderTransform = rotation };
        parent.Children.Add(image);
        parent.Measure(new Size(280, 280));
        parent.Arrange(new Rect(0, 0, 280, 280));
        TouchZone? Hit(double x, double y)
        {
            var canvas = sprite.Metrics.ToCanvas(new Point(x, y));
            var screen = rotation.Transform(canvas);
            screen = new Point(screen.X * size * dpi - 300, screen.Y * size * dpi);
            var inParent = new Point((screen.X + 300) / (size * dpi), screen.Y / (size * dpi));
            return sprite.Hit(parent.TranslatePoint(inParent, image));
        }
        Assert.Equal(TouchZone.Head, Hit(580, 350));
        Assert.Equal(TouchZone.Body, Hit(590, 805));
        Assert.Null(Hit(10, 10));
    });
}
