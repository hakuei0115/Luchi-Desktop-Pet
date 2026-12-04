using System.Diagnostics;

namespace Luchi.DesktopPet;

// 正式版的時間來源：系統時鐘。
internal sealed class SystemPetClock : IPetClock
{
    private readonly Stopwatch _inactivity = Stopwatch.StartNew();

    public TimeSpan SinceLastInteraction => _inactivity.Elapsed;

    public void MarkInteraction() => _inactivity.Restart();

    public DateTime Now => DateTime.Now;

    public long TickCountMilliseconds => Environment.TickCount64;
}
