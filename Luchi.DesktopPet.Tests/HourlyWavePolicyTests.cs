namespace Luchi.DesktopPet.Tests;

public class HourlyWavePolicyTests
{
    private static DateTime At(int hour, int minute, int second = 0) =>
        new(2026, 12, 4, hour, minute, second);

    [Fact]
    public void StartupHour_DoesNotWaveAgain()
    {
        var policy = new HourlyWavePolicy(At(9, 59));

        Assert.False(policy.ShouldWave(At(9, 59, 30), canWave: true));
    }

    [Fact]
    public void NewHour_WavesOnce()
    {
        var policy = new HourlyWavePolicy(At(9, 30));

        Assert.True(policy.ShouldWave(At(10, 0), canWave: true));
        Assert.False(policy.ShouldWave(At(10, 0, 30), canWave: true));
        Assert.False(policy.ShouldWave(At(10, 4), canWave: true));
    }

    [Fact]
    public void Busy_WavesLaterWithinGrace()
    {
        var policy = new HourlyWavePolicy(At(9, 30));

        Assert.False(policy.ShouldWave(At(10, 0), canWave: false));
        Assert.False(policy.ShouldWave(At(10, 2), canWave: false));
        Assert.True(policy.ShouldWave(At(10, 3), canWave: true));
    }

    [Fact]
    public void Busy_PastGrace_SkipsThisHour()
    {
        var policy = new HourlyWavePolicy(At(9, 30));

        Assert.False(policy.ShouldWave(At(10, 0), canWave: false));
        Assert.False(policy.ShouldWave(
            At(10, HourlyWavePolicy.GraceMinutes), canWave: true));
        Assert.False(policy.ShouldWave(At(10, 30), canWave: true));
    }

    [Fact]
    public void LastGraceMinute_StillWaves()
    {
        var policy = new HourlyWavePolicy(At(9, 30));

        Assert.True(policy.ShouldWave(
            At(10, HourlyWavePolicy.GraceMinutes - 1, 59), canWave: true));
    }

    [Fact]
    public void MarkHandled_PreventsWaveInSameHour()
    {
        var policy = new HourlyWavePolicy(At(9, 30));

        policy.MarkHandled(At(10, 1));

        Assert.False(policy.ShouldWave(At(10, 2), canWave: true));
        Assert.True(policy.ShouldWave(At(11, 0), canWave: true));
    }

    [Fact]
    public void WavesEveryHour()
    {
        var policy = new HourlyWavePolicy(At(8, 30));

        Assert.True(policy.ShouldWave(At(9, 0), canWave: true));
        Assert.True(policy.ShouldWave(At(10, 0), canWave: true));
        Assert.True(policy.ShouldWave(At(11, 1), canWave: true));
    }

    [Fact]
    public void SameHourOnNextDay_Waves()
    {
        var policy = new HourlyWavePolicy(At(10, 30));

        Assert.True(policy.ShouldWave(At(10, 0).AddDays(1), canWave: true));
    }
}
