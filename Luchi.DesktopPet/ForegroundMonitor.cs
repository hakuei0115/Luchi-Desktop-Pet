using System.Runtime.InteropServices;

namespace Luchi.DesktopPet;

// 前景程式可原地進出全螢幕。只訂閱前景切換與該視窗執行緒的位置事件，
// 不輪詢、不讀取標題，也不依賴視線追蹤。OutOfContext 回呼在註冊的 UI 執行緒執行。
internal sealed class ForegroundMonitor : IDisposable
{
    private const uint Foreground = 0x0003, LocationChanged = 0x800B;
    private readonly WinEventProc _callback;
    private nint _focusHook, _boundsHook, _window;
    internal event Action? Changed;

    internal ForegroundMonitor() => _callback = OnEvent;

    internal void Start()
    {
        if (_focusHook == 0)
            _focusHook = SetWinEventHook(Foreground, Foreground, 0, _callback, 0, 0, 0);
    }

    internal void ObserveBounds(nint window)
    {
        if (_window == window)
            return;
        Remove(ref _boundsHook);
        _window = window;
        if (window == 0)
            return;
        uint thread = GetWindowThreadProcessId(window, out uint process);
        if (thread != 0 && process != Environment.ProcessId)
            _boundsHook = SetWinEventHook(LocationChanged, LocationChanged, 0, _callback, process, thread, 0);
    }

    private void OnEvent(nint hook, uint kind, nint window, int id, int child, uint thread, uint time)
    {
        if (hook == _focusHook || (hook == _boundsHook && window == _window && id == 0 && child == 0))
            Changed?.Invoke();
    }

    private static void Remove(ref nint handle)
    {
        if (handle != 0)
            UnhookWinEvent(handle);
        handle = 0;
    }

    internal void Stop()
    {
        Remove(ref _boundsHook);
        Remove(ref _focusHook);
        _window = 0;
    }

    public void Dispose() => Stop();

    private delegate void WinEventProc(nint hook, uint kind, nint window, int id, int child, uint thread, uint time);

    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(uint min, uint max, nint module, WinEventProc callback,
        uint process, uint thread, uint flags);
    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint process);
}
