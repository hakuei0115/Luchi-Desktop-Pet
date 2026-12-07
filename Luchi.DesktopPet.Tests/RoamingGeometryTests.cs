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

    // ---- ChooseRoamingDistance ----

    [Fact]
    public void Distance_NearWalk_ScalesLogicalRange()
    {
        Assert.Equal(180, RoamingGeometry.ChooseRoamingDistance(false, 0, 120, 220, 1.5, 1920));
        Assert.Equal(330, RoamingGeometry.ChooseRoamingDistance(false, 1, 120, 220, 1.5, 1920));
    }

    [Fact]
    public void Distance_FarWalk_IsAShareOfWorkAreaWidth()
    {
        Assert.Equal(672, RoamingGeometry.ChooseRoamingDistance(true, 0, 120, 220, 1.5, 1920));
        Assert.Equal(1344, RoamingGeometry.ChooseRoamingDistance(true, 1, 120, 220, 1.5, 1920));
    }

    [Fact]
    public void Distance_FarWalk_IsAlwaysLongerThanNearWalk()
    {
        int farShortest = RoamingGeometry.ChooseRoamingDistance(true, 0, 120, 220, 2, 1920);
        int nearLongest = RoamingGeometry.ChooseRoamingDistance(false, 1, 120, 220, 2, 1920);

        Assert.True(farShortest > nearLongest);
    }

    [Fact]
    public void Distance_RollOutsideZeroToOne_IsClamped()
    {
        Assert.Equal(
            RoamingGeometry.ChooseRoamingDistance(false, 1, 120, 220, 1, 1920),
            RoamingGeometry.ChooseRoamingDistance(false, 5, 120, 220, 1, 1920));
    }

    // ---- SelectRestTarget / IsAtRestSpot ----

    [Fact]
    public void RestTarget_LeftHalf_GoesToBottomLeftCorner() =>
        Assert.Equal(new Drawing.Point(0, 1040 - 380), RoamingGeometry.SelectRestTarget(Pet(600), WorkArea));

    [Fact]
    public void RestTarget_RightHalf_GoesToBottomRightCorner() =>
        Assert.Equal(new Drawing.Point(RightLimit, 1040 - 380), RoamingGeometry.SelectRestTarget(Pet(1200), WorkArea));

    [Fact]
    public void RestTarget_CenteredWindow_PicksARegularSideAndStaysInsideWorkArea()
    {
        // 960 - 150 = 810 剛好置中。
        var target = RoamingGeometry.SelectRestTarget(Pet(810), WorkArea);

        Assert.True(WorkArea.Contains(new Drawing.Rectangle(target, new Drawing.Size(300, 380))));
    }

    [Fact]
    public void RestTarget_WorkAreaNotAtOrigin_UsesItsOwnEdges()
    {
        var work = new Drawing.Rectangle(1920, 0, 1920, 1040);
        var bounds = new Drawing.Rectangle(2000, 300, 300, 380);

        Assert.Equal(new Drawing.Point(1920, 660), RoamingGeometry.SelectRestTarget(bounds, work));
    }

    [Fact]
    public void RestTarget_TargetCanBeWalkedTo()
    {
        var bounds = Pet(600);
        var target = RoamingGeometry.SelectRestTarget(bounds, WorkArea);

        Assert.True(RoamingGeometry.IsRoamingStepAllowed(bounds, WorkArea, target, target));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(12, true)]
    [InlineData(13, false)]
    [InlineData(600, false)]
    public void IsAtRestSpot_UsesHorizontalTolerance(int left, bool expected) =>
        Assert.Equal(expected, RoamingGeometry.IsAtRestSpot(Pet(left, 100), new Drawing.Point(0, 660), 12));
}
