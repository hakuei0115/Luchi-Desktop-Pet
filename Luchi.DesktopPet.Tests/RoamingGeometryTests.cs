using Drawing = System.Drawing;

namespace Luchi.DesktopPet.Tests;

public class RoamingGeometryTests
{
    private static readonly Drawing.Rectangle WorkArea = new(0, 0, 1920, 1040);

    private static Drawing.Rectangle Pet(int left, int top = 600) =>
        new(left, top, 300, 380);

    private const int LeftLimit = 0;
    private const int RightLimit = 1920 - 300;

    // ---- CanRoamWithinWorkArea ----

    [Fact]
    public void CanRoam_WindowInsideWorkArea_IsTrue() =>
        Assert.True(RoamingGeometry.CanRoamWithinWorkArea(Pet(500), WorkArea));

    [Fact]
    public void CanRoam_PartlyOutsideButOverlapping_IsTrue() =>
        Assert.True(RoamingGeometry.CanRoamWithinWorkArea(Pet(-100), WorkArea));

    [Fact]
    public void CanRoam_CompletelyOutside_IsFalse() =>
        Assert.False(RoamingGeometry.CanRoamWithinWorkArea(Pet(-300), WorkArea));

    [Fact]
    public void CanRoam_ZeroSize_IsFalse() =>
        Assert.False(RoamingGeometry.CanRoamWithinWorkArea(
            new Drawing.Rectangle(100, 100, 0, 0), WorkArea));

    [Fact]
    public void CanRoam_LargerThanWorkArea_IsFalse() =>
        Assert.False(RoamingGeometry.CanRoamWithinWorkArea(
            new Drawing.Rectangle(0, 0, 2000, 380), WorkArea));

    // ---- SelectRoamingTarget ----

    [Fact]
    public void Target_InMiddle_PrefersRequestedDirection()
    {
        var bounds = Pet(800);

        Assert.Equal(
            800 - 150,
            RoamingGeometry.SelectRoamingTarget(bounds, WorkArea, 150, 120, preferLeft: true));
        Assert.Equal(
            800 + 150,
            RoamingGeometry.SelectRoamingTarget(bounds, WorkArea, 150, 120, preferLeft: false));
    }

    [Fact]
    public void Target_NearLeftEdge_PrefersLeftButGoesRightWhenTooShort()
    {
        // 往左只剩 30 px，不足最短距離 120，改往右走。
        var bounds = Pet(30);

        Assert.Equal(
            30 + 200,
            RoamingGeometry.SelectRoamingTarget(bounds, WorkArea, 200, 120, preferLeft: true));
    }

    [Fact]
    public void Target_NearRightEdge_PrefersRightButGoesLeftWhenTooShort()
    {
        var bounds = Pet(RightLimit - 30);

        Assert.Equal(
            RightLimit - 30 - 200,
            RoamingGeometry.SelectRoamingTarget(bounds, WorkArea, 200, 120, preferLeft: false));
    }

    [Fact]
    public void Target_ExactlyAtLeftEdge_MovesRight()
    {
        var bounds = Pet(LeftLimit);

        Assert.Equal(
            200,
            RoamingGeometry.SelectRoamingTarget(bounds, WorkArea, 200, 120, preferLeft: true));
    }

    [Fact]
    public void Target_ClippedOnLeft_MovesInwardRegardlessOfPreference()
    {
        var bounds = Pet(-200);

        Assert.Equal(
            0,
            RoamingGeometry.SelectRoamingTarget(bounds, WorkArea, 150, 120, preferLeft: true));
        Assert.Equal(
            -200 + 250,
            RoamingGeometry.SelectRoamingTarget(bounds, WorkArea, 250, 120, preferLeft: true));
    }

    [Fact]
    public void Target_ClippedOnRight_MovesInwardRegardlessOfPreference()
    {
        var bounds = Pet(RightLimit + 200);

        Assert.Equal(
            RightLimit,
            RoamingGeometry.SelectRoamingTarget(bounds, WorkArea, 150, 120, preferLeft: false));
    }

    [Fact]
    public void Target_NeverLeavesWorkAreaForWindowsInside()
    {
        for (int left = LeftLimit; left <= RightLimit; left += 7)
        {
            foreach (int distance in new[] { 120, 170, 220 })
            {
                foreach (bool preferLeft in new[] { true, false })
                {
                    int target = RoamingGeometry.SelectRoamingTarget(
                        Pet(left), WorkArea, distance, 120, preferLeft);

                    Assert.InRange(target, LeftLimit, RightLimit);
                }
            }
        }
    }

    // ---- IsRoamingStepAllowed ----

    [Fact]
    public void Step_InsideWorkArea_IsAllowed()
    {
        var bounds = Pet(500);

        Assert.True(RoamingGeometry.IsRoamingStepAllowed(
            bounds, WorkArea, new Drawing.Point(520, bounds.Top), new Drawing.Point(700, bounds.Top)));
    }

    [Fact]
    public void Step_DestinationOutsideWorkArea_IsRejected()
    {
        var bounds = Pet(500);

        Assert.False(RoamingGeometry.IsRoamingStepAllowed(
            bounds, WorkArea, new Drawing.Point(520, bounds.Top), new Drawing.Point(RightLimit + 50, bounds.Top)));
    }

    [Fact]
    public void Step_BeyondRightLimit_IsRejected()
    {
        var bounds = Pet(RightLimit - 10);

        Assert.False(RoamingGeometry.IsRoamingStepAllowed(
            bounds, WorkArea, new Drawing.Point(RightLimit + 5, bounds.Top), new Drawing.Point(RightLimit, bounds.Top)));
    }

    [Fact]
    public void Step_PartlyClippedWindowMovingInward_IsAllowed()
    {
        var bounds = Pet(-100);

        Assert.True(RoamingGeometry.IsRoamingStepAllowed(
            bounds, WorkArea, new Drawing.Point(-80, bounds.Top), new Drawing.Point(100, bounds.Top)));
    }

    [Fact]
    public void Step_PartlyClippedWindowMovingFurtherOut_IsRejected()
    {
        var bounds = Pet(-100);

        Assert.False(RoamingGeometry.IsRoamingStepAllowed(
            bounds, WorkArea, new Drawing.Point(-120, bounds.Top), new Drawing.Point(100, bounds.Top)));
    }

    [Fact]
    public void Step_VerticalMoveOutsideWorkArea_IsRejected()
    {
        var bounds = Pet(500, top: 600);

        Assert.False(RoamingGeometry.IsRoamingStepAllowed(
            bounds, WorkArea, new Drawing.Point(500, 700), new Drawing.Point(500, 600)));
    }
}
