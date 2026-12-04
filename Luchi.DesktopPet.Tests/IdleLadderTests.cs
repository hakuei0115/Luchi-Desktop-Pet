namespace Luchi.DesktopPet.Tests;

public class IdleLadderTests
{
    private static TimeSpan Minutes(double m) => TimeSpan.FromMinutes(m);

    [Fact]
    public void Default_UsesOneThreeFiveMinutes()
    {
        var ladder = IdleLadder.Default;

        Assert.True(ladder.TryGetNext(IdleStage.Idle, out var t1, out var n1));
        Assert.Equal((Minutes(1), IdleStage.Reading), (t1, n1));

        Assert.True(ladder.TryGetNext(IdleStage.Reading, out var t2, out var n2));
        Assert.Equal((Minutes(3), IdleStage.Sad), (t2, n2));

        Assert.True(ladder.TryGetNext(IdleStage.Sad, out var t3, out var n3));
        Assert.Equal((Minutes(5), IdleStage.Sleeping), (t3, n3));
    }

    [Fact]
    public void TryGetNext_WhenSleeping_HasNoNextStage()
    {
        Assert.False(
            IdleLadder.Default.TryGetNext(
                IdleStage.Sleeping, out var threshold, out var next));

        Assert.Equal(TimeSpan.Zero, threshold);
        Assert.Equal(IdleStage.Sleeping, next);
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(15, 45)]
    [InlineData(59.5, 0.5)]
    public void Remaining_FromIdle_CountsDownToReading(
        double elapsedSeconds,
        double expectedSeconds)
    {
        var remaining = IdleLadder.Default.Remaining(
            IdleStage.Idle,
            TimeSpan.FromSeconds(elapsedSeconds));

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), remaining);
    }

    [Fact]
    public void Remaining_IsMeasuredFromLastInteractionNotFromPreviousStage()
    {
        // Reading 的門檻是累計 3 分鐘；已過 1 分 30 秒，還剩 1 分 30 秒。
        var remaining = IdleLadder.Default.Remaining(
            IdleStage.Reading,
            TimeSpan.FromSeconds(90));

        Assert.Equal(TimeSpan.FromSeconds(90), remaining);
    }

    [Theory]
    [InlineData(0, 61)]
    [InlineData(1, 600)]
    [InlineData(2, 300)]
    public void Remaining_WhenOverdue_IsZero(int stageIndex, double seconds)
    {
        var remaining = IdleLadder.Default.Remaining(
            (IdleStage)stageIndex,
            TimeSpan.FromSeconds(seconds));

        Assert.Equal(TimeSpan.Zero, remaining);
    }

    [Fact]
    public void Remaining_WhenSleeping_IsNull() =>
        Assert.Null(IdleLadder.Default.Remaining(
            IdleStage.Sleeping, TimeSpan.FromMinutes(10)));

    [Fact]
    public void WalkingPastAThreshold_ResumesWithNoRemainingTime()
    {
        // 走路途中跨過 1 分鐘：走完回到 Idle 時剩餘時間為零，會立刻進入 Reading。
        var remaining = IdleLadder.Default.Remaining(
            IdleStage.Idle,
            TimeSpan.FromSeconds(62));

        Assert.Equal(TimeSpan.Zero, remaining);
    }

    [Fact]
    public void CustomThresholds_AreHonored()
    {
        var ladder = new IdleLadder(
            TimeSpan.FromSeconds(8),
            TimeSpan.FromSeconds(14),
            TimeSpan.FromSeconds(20));

        Assert.Equal(
            TimeSpan.FromSeconds(14),
            ladder.Remaining(IdleStage.Reading, TimeSpan.Zero));
    }

    [Theory]
    [InlineData(0, 3, 5)]
    [InlineData(-1, 3, 5)]
    [InlineData(1, 1, 5)]
    [InlineData(1, 3, 3)]
    [InlineData(3, 2, 5)]
    public void Constructor_RejectsNonIncreasingThresholds(
        double reading,
        double sad,
        double sleeping)
    {
        Assert.Throws<ArgumentException>(() =>
            new IdleLadder(Minutes(reading), Minutes(sad), Minutes(sleeping)));
    }
}
