using Drawing = System.Drawing;

namespace Luchi.DesktopPet.Tests;

public sealed class GroundGeometryTests
{
    private static readonly Drawing.Rectangle WorkArea = new(0, 0, 1920, 1128);
    private const int FootGap = 30;

    private static Drawing.Rectangle Ground => GroundGeometry.GroundArea(WorkArea, FootGap);

    private static Drawing.Rectangle Pet(int top, int left = 600) => new(left, top, 450, 570);

    [Fact]
    public void GroundArea_ExtendsTheBottomByTheFootGap()
    {
        Assert.Equal(new Drawing.Rectangle(0, 0, 1920, 1158), Ground);
    }

    [Fact]
    public void GroundArea_NegativeGapIsIgnored() =>
        Assert.Equal(WorkArea, GroundGeometry.GroundArea(WorkArea, -10));

    [Fact]
    public void GroundArea_KeepsTheWorkAreaOrigin()
    {
        var second = new Drawing.Rectangle(1920, 40, 1920, 1000);

        Assert.Equal(
            new Drawing.Rectangle(1920, 40, 1920, 1030),
            GroundGeometry.GroundArea(second, 30));
    }

    [Fact]
    public void GroundTop_PutsTheWindowBottomOnTheGround() =>
        Assert.Equal(1158 - 570, GroundGeometry.GroundTop(Pet(0), Ground));

    [Fact]
    public void GroundTop_WindowTallerThanTheArea_StaysAtTheTop()
    {
        var tall = new Drawing.Rectangle(0, 0, 450, 2000);

        Assert.Equal(0, GroundGeometry.GroundTop(tall, Ground));
    }

    [Theory]
    [InlineData(588, false)]   // 剛好站在地上
    [InlineData(585, false)]   // 差 3 px，在容許範圍內
    [InlineData(584, false)]   // 差 4 px，仍算站在地上
    [InlineData(583, true)]    // 差 5 px
    [InlineData(100, true)]
    [InlineData(700, false)]   // 比地面還低（部分在螢幕外）不算在半空中
    public void IsAboveGround_UsesTheTolerance(int top, bool expected) =>
        Assert.Equal(expected, GroundGeometry.IsAboveGround(Pet(top), Ground));

    [Fact]
    public void IsAboveGround_CustomTolerance()
    {
        Assert.False(GroundGeometry.IsAboveGround(Pet(560), Ground, tolerance: 30));
        Assert.True(GroundGeometry.IsAboveGround(Pet(550), Ground, tolerance: 30));
    }

    [Fact]
    public void FallTop_AtTimeZero_IsTheStart() =>
        Assert.Equal(100, GroundGeometry.FallTop(100, 588, 0, 3000));

    [Fact]
    public void FallTop_FollowsFreeFall()
    {
        // 0.1 秒：1/2 * 3000 * 0.01 = 15 px。
        Assert.Equal(115, GroundGeometry.FallTop(100, 588, 0.1, 3000));
        // 0.2 秒：60 px。
        Assert.Equal(160, GroundGeometry.FallTop(100, 588, 0.2, 3000));
    }

    [Fact]
    public void FallTop_AcceleratesSoEachStepIsLongerThanTheLast()
    {
        int a = GroundGeometry.FallTop(0, 10000, 0.1, 3000);
        int b = GroundGeometry.FallTop(0, 10000, 0.2, 3000);
        int c = GroundGeometry.FallTop(0, 10000, 0.3, 3000);

        Assert.True(c - b > b - a);
    }

    [Fact]
    public void FallTop_NeverGoesBelowTheGround()
    {
        Assert.Equal(588, GroundGeometry.FallTop(100, 588, 5, 3000));
        Assert.Equal(588, GroundGeometry.FallTop(100, 588, 0.9, 3000));
    }

    [Fact]
    public void FallTop_ReachesTheGroundInAFractionOfASecond()
    {
        // 從螢幕中間（約 490 px）落下，大約半秒內落地。
        int top = GroundGeometry.FallTop(98, 588, 0.6, 3000);

        Assert.Equal(588, top);
    }
}
