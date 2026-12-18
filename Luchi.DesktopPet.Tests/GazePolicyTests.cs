namespace Luchi.DesktopPet.Tests;

public class GazePolicyTests
{
    [Theory]
    [InlineData(1, -1)]
    [InlineData(1, 1)]
    [InlineData(1.5, -1)]
    [InlineData(1.5, 1)]
    [InlineData(2, -1)]
    [InlineData(2, 1)]
    public void RadiusAndDirectionUseWindowDip(double scale, int sign)
    {
        var policy = new GazePolicy();
        GazeDirection Read(double x, double y, long now) =>
            policy.Sample(sign * x * scale, y * scale, scale, scale, now);
        var expected = sign < 0 ? GazeDirection.Left : GazeDirection.Right;
        Assert.Equal(GazeDirection.None, Read(20, 0, 0));
        Assert.Equal(GazeDirection.None, Read(300, 1, 0));
        Assert.Equal(expected, Read(300, 0, 0));
        Assert.Equal(expected, Read(330, 0, 100));
        Assert.Equal(GazeDirection.None, Read(330, 1, 200));
        Assert.Equal(GazeDirection.None, Read(100, 0, 4999));
        Assert.Equal(expected, Read(100, 0, 5000));
        Assert.Equal(GazeDirection.None, Read(100, 0, 6000));
        policy.Cancel();
        Assert.Equal(GazeDirection.None, Read(100, 0, 20000));
        policy.LeaveRange();
        Assert.Equal(expected, Read(100, 0, 21000));
    }
}
