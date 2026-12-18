using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luchi.DesktopPet.Tests;

public sealed class ParticleTests
{
    [Fact]
    public void EffectsOnlyFollowTheirOwnFeedback()
    {
        foreach (var food in Enum.GetValues<PetFood>())
        foreach (var result in Enum.GetValues<FeedResult>())
        {
            var expected = result != FeedResult.Ate ? ParticleKind.None :
                food == PetFood.Tea ? ParticleKind.Steam : ParticleKind.Sparkles;
            Assert.Equal(expected, ParticlePlan.For(InteractionKind.Feeding, food, result, false));
        }

        foreach (var kind in Enum.GetValues<InteractionKind>().Where(x => x != InteractionKind.Feeding))
        {
            Assert.Equal(kind == InteractionKind.HeadPat ? ParticleKind.Hearts : ParticleKind.None,
                ParticlePlan.For(kind, PetFood.Tea, FeedResult.Ate, false));
        }
        Assert.Equal(ParticleKind.Stars, ParticlePlan.For(InteractionKind.IdleAction, default, default, true));
    }

    [Fact]
    public void BurstsFitAlongsideThreeZsAndRespectTheCanvas()
    {
        foreach (var kind in Enum.GetValues<ParticleKind>())
        {
            var plan = ParticlePlan.Get(kind);
            Assert.True(plan.Count + 3 <= MotionSettings.MaxParticles);
            foreach (var p in plan)
            {
                Assert.InRange(p.DurationMs, 600, 1200);
                Assert.InRange(p.X + p.Drift, 10, 270);
                Assert.InRange(p.Y - p.Rise, 10, 270);
            }
        }
    }

    [Fact]
    public void ReplacingTheBurstNeverDuplicatesMarksOrKeepsOldParticles() => WpfTest.OnSta(() =>
    {
        var layer = new ParticleLayer(() => { });
        var mark = new DrawingImage();
        layer.SetMark(mark, true);
        for (int i = 0; i < 3; i++)
        foreach (var kind in Enum.GetValues<ParticleKind>())
        {
            layer.Play(kind);
            Assert.Equal(ParticlePlan.Get(kind).Count, layer.Count);
            Assert.Same(mark, layer.Mark);
        }
        layer.Play(ParticleKind.None);
        layer.SetMark(mark, false);
        Assert.Single(layer.Children);
        Assert.False(((UIElement)layer.Children[0]).HasAnimatedProperties);
        Assert.False(layer.IsHitTestVisible);
    });

    [Theory]
    [InlineData("standing")]
    [InlineData("sitting")]
    [InlineData("lying")]
    public void ExistingZsOnlyAppearInTheInputTransparentLayer(string phase) => WpfTest.OnSta(() =>
    {
        var metrics = phase switch
        {
            "standing" => PoseMetrics.SleepStanding,
            "sitting" => PoseMetrics.SleepySit,
            _ => PoseMetrics.SleepLying
        };
        var sprite = PetSpriteFactory.CreatePose(metrics);
        Assert.NotNull(sprite.Decoration);
        byte[] Render(ImageSource source)
        {
            var drawing = new DrawingVisual();
            using (var dc = drawing.RenderOpen())
                dc.DrawImage(source, new Rect(0, 0, 280, 280));
            var image = new RenderTargetBitmap(840, 840, 288, 288, PixelFormats.Pbgra32);
            image.Render(drawing);
            var data = new byte[840 * 840 * 4];
            image.CopyPixels(data, 840 * 4, 0);
            return data;
        }
        bool ContainsInk(byte[] data, Rect source)
        {
            var top = metrics.ToCanvas(source.TopLeft);
            var bottom = metrics.ToCanvas(source.BottomRight);
            for (int y = (int)Math.Ceiling(top.Y * 3); y < (int)(bottom.Y * 3); y++)
            {
                for (int x = (int)Math.Ceiling(top.X * 3); x < (int)(bottom.X * 3); x++)
                {
                    if (data[(y * 840 + x) * 4 + 3] < 80)
                        continue;
                    Assert.Null(sprite.Hit(new Point(x / 3d, y / 3d)));
                    return true;
                }
            }
            return false;
        }
        Assert.False(ContainsInk(Render(sprite.Body), metrics.Decoration));
        var marks = Render(sprite.Decoration);
        Assert.True(ContainsInk(marks, metrics.Decoration));
        if (phase == "standing")
        {
            Assert.True(ContainsInk(marks, new Rect(930, 278, 40, 37)));
            Assert.True(ContainsInk(marks, new Rect(960, 224, 54, 52)));
            Assert.True(ContainsInk(marks, new Rect(1005, 175, 62, 49)));
            Assert.Equal(20, metrics.ToCanvas(new Point(615, 26)).Y, 8);
            Assert.Equal(new Point(140, 270), metrics.ToCanvas(new Point(615, 1307)));
            Assert.NotNull(sprite.Hit(metrics.ToCanvas(new Point(949, 358))));
        }
    });
}
