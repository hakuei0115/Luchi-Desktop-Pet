namespace Luchi.DesktopPet;

// 小角度阻尼單擺，輸入為水平速度。直接解每段的位移，避免滑鼠回報率改變擺幅。
internal sealed class DragSwing
{
    private double _velocity;
    private int _left;
    private long? _lastMove;
    private long _updated;

    internal double Angle { get; private set; }
    internal bool Moving => Math.Abs(Angle) > 0.01 || Math.Abs(_velocity) > 0.1;

    internal void Move(int left, double dpi, long now)
    {
        if (_lastMove is long last)
        {
            long elapsed = now - last;
            if (elapsed < 8)
                return;
            if (elapsed <= 100 && dpi > 0)
            {
                double speed = (left - (double)_left) * 1000 / elapsed / dpi;
                double target = Math.Clamp(speed / MotionSettings.SwingSpeed, -1, 1) * MotionSettings.SwingLimit;
                Advance(target, now);
            }
            else
                Advance(0, now);
        }
        _updated = now;
        _lastMove = now;
        _left = left;
    }

    internal void Coast(long now)
    {
        if (_lastMove is long last && now - last >= 48)
            Advance(0, now);
    }

    private void Advance(double target, long now)
    {
        double dt = Math.Clamp((now - _updated) / 1000d, 0, 1);
        _updated = now;
        const double omega = MotionSettings.SwingFrequency;
        const double decay = MotionSettings.SwingDamping * omega;
        double frequency = Math.Sqrt(omega * omega - decay * decay);
        double gain = Math.Exp(-decay * dt);
        var (sin, cos) = Math.SinCos(frequency * dt);
        double offset = Angle - target;
        double b = (_velocity + decay * offset) / frequency;
        double next = target + gain * (offset * cos + b * sin);
        Angle = Math.Clamp(next, -MotionSettings.SwingLimit, MotionSettings.SwingLimit);
        _velocity = next == Angle
            ? gain * (_velocity * cos - (decay * b + frequency * offset) * sin)
            : 0;
    }

    internal static double Returning(double start, long elapsedMs)
    {
        double t = 1 - Math.Clamp(elapsedMs / (double)MotionSettings.SwingReleaseMs, 0, 1);
        return start * t * t;
    }
}
