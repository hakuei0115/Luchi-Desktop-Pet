namespace Luchi.DesktopPet;

internal enum SleepPhase { Standing, Sitting, Lying }

internal static class SleepPhases
{
    internal const long SitAfterMs = 8000, LieAfterMs = 30000;
    internal static readonly TimeSpan WakeFade = TimeSpan.FromMilliseconds(120);
    internal static readonly TimeSpan WakeHold = TimeSpan.FromMilliseconds(160);

    internal static (SleepPhase Phase, TimeSpan? Remaining) At(long elapsedMs, bool enabled)
    {
        if (!enabled) return (SleepPhase.Standing, null);
        if (elapsedMs < SitAfterMs)
            return (SleepPhase.Standing, TimeSpan.FromMilliseconds(SitAfterMs - elapsedMs));
        if (elapsedMs < LieAfterMs)
            return (SleepPhase.Sitting, TimeSpan.FromMilliseconds(LieAfterMs - elapsedMs));
        return (SleepPhase.Lying, null);
    }
}
