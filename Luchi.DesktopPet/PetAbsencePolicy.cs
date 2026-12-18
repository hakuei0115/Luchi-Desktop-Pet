namespace Luchi.DesktopPet;

// Separate from IdleLadder: restoring the window restarts rest, but is not a visit.
internal sealed class PetAbsencePolicy(long started)
{
    internal const long DelayMs = 20 * 60 * 1000;
    private long _lastInteraction = started;
    private bool _reminded;

    public long? Remaining(long now) =>
        _reminded ? null : Math.Max(0, DelayMs - (now - _lastInteraction));

    public bool Interacted(long now)
    {
        bool returning = now - _lastInteraction >= DelayMs;
        _lastInteraction = now;
        _reminded = false;
        return returning;
    }

    public bool TryRemind(long now)
    {
        if (Remaining(now) != 0)
            return false;
        _reminded = true;
        return true;
    }
}
