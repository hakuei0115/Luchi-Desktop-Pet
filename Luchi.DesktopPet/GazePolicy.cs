namespace Luchi.DesktopPet;

internal enum GazeDirection { None, Left, Right }

internal sealed class GazePolicy
{
    private const double EntryDip = 300, ExitDip = 330, CenterDip = 20;
    private const long HoldMs = 1000, CooldownMs = 4000;
    private long _started;
    private bool _used;
    private long _available;
    public GazeDirection Direction { get; private set; }

    public void Cancel() => Direction = GazeDirection.None;

    public void LeaveRange()
    {
        Cancel();
        _used = false;
    }

    // Only the direction and deadline survive a sample.
    public GazeDirection Sample(double dxPx, double dyPx, double dpiX, double dpiY, long now)
    {
        double x = dxPx / dpiX, y = dyPx / dpiY;
        double squared = x * x + y * y;
        if (squared > ExitDip * ExitDip)
        {
            LeaveRange();
        }
        else if (Direction != GazeDirection.None)
        {
            if (now - _started >= HoldMs)
                Cancel();
        }
        else if (!_used && now >= _available && squared <= EntryDip * EntryDip && Math.Abs(x) > CenterDip)
        {
            Direction = x < 0 ? GazeDirection.Left : GazeDirection.Right;
            _used = true;
            _started = now;
            _available = now + HoldMs + CooldownMs;
        }
        return Direction;
    }
}
