using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Luchi.DesktopPet.Tests;

public class WalkMotionTests
{
    [Fact]
    public void OnlyAlternateFootContactsStartPulses() => WpfTest.OnSta(() =>
    {
        var scale = new ScaleTransform(1, 1, 140, 270);
        for (int frame = 0; frame < 6; frame++)
        {
            WalkMotion.Step(scale, frame, true);
            Assert.Equal(frame is 0 or 3, scale.HasAnimatedProperties);
            WalkMotion.Reset(scale);
        }
    });

    [Fact]
    public void DisablingClearsBothAxesAndSkipsNewClocks() => WpfTest.OnSta(() =>
    {
        var scale = new ScaleTransform(1, 1, 140, 270);
        WalkMotion.Turn(scale, true);
        Assert.True(scale.HasAnimatedProperties);
        WalkMotion.Step(scale, 0, true);
        WalkMotion.Reset(scale);
        WalkMotion.Turn(scale, false);
        WalkMotion.Step(scale, 3, false);
        Assert.False(scale.HasAnimatedProperties);
        Assert.True(scale.Value.IsIdentity);
    });

    [Theory]
    [InlineData(false, 40, 1, 0.996)]
    [InlineData(false, 85, 1, 1.001)]
    [InlineData(false, 120, 1, 1)]
    [InlineData(true, 75, 0.98, 1)]
    [InlineData(true, 180, 1, 1)]
    public void PulsesKeepFeetPlantedAndFinishWithinExistingTimers(bool turn, int ms, double x, double y)
        => WpfTest.OnSta(() =>
        {
            var scale = new ScaleTransform(1, 1, 140, 270);
            var animation = turn ? WalkMotion.Pivot : WalkMotion.Footfall;
            Assert.True(animation.IsFrozen);
            Assert.Equal(FillBehavior.Stop, animation.FillBehavior);
            var clock = animation.CreateClock();
            scale.ApplyAnimationClock(turn ? ScaleTransform.ScaleXProperty : ScaleTransform.ScaleYProperty, clock);
            clock.Controller!.Begin();
            clock.Controller.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(ms), TimeSeekOrigin.BeginTime);
            Assert.Equal(x, scale.ScaleX, 6);
            Assert.Equal(y, scale.ScaleY, 6);
            Assert.Equal(new Point(140, 270), scale.Transform(new Point(140, 270)));
            WalkMotion.Reset(scale);
            Assert.True(scale.Value.IsIdentity);
        });
}
