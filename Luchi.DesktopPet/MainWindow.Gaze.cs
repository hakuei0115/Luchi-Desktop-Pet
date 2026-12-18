using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private readonly DispatcherTimer _gazeTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly GazePolicy _gaze = new();

    private void SetGazeEnabled(bool enabled)
    {
        _settings.GazeTrackingEnabled = enabled;
        _settings.Save();
        StopGaze();
        if (_state == PetState.Idle)
            StartGaze();
    }

    private bool _sessionLocked;
    private void InitializeGaze()
    {
        _gazeTimer.Tick += SampleGaze;
        Microsoft.Win32.SystemEvents.SessionSwitch += SessionChanged;
        Closed += (_, _) => Microsoft.Win32.SystemEvents.SessionSwitch -= SessionChanged;
    }

    private void SessionChanged(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason is not (Microsoft.Win32.SessionSwitchReason.SessionLock or
            Microsoft.Win32.SessionSwitchReason.SessionUnlock))
            return;
        Dispatcher.InvokeAsync(() =>
        {
            _sessionLocked = e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock;
            if (_sessionLocked)
                StopGaze();
            else if (_state == PetState.Idle)
                StartGaze();
            SyncMotionAvailability();
        });
    }

    private void StartGaze()
    {
        if (_settings.GazeTrackingEnabled && !_sessionLocked && !_isPressPending && IsPetWindowAvailable())
            _gazeTimer.Start();
    }

    private void StopGaze(bool restoreImage = true)
    {
        _gazeTimer.Stop();
        CancelGaze(restoreImage);
    }

    private void CancelGaze(bool restoreImage = true)
    {
        if (_gaze.Direction == GazeDirection.None)
            return;
        _gaze.Cancel();
        if (!restoreImage)
            return;
        PetImage.Source = _idleSprite;
        StartIdleBlink();
    }

    // 狀態／小動作先退出 Idle；視線只在 Idle 暫借眨眼的畫面。
    // 取消後重排眨眼，切態則由新狀態接管。只讀當下座標，不保存、不傳送。
    private void SampleGaze(object? sender, EventArgs e)
    {
        if (_state != PetState.Idle || _isPressPending || !IsPetWindowAvailable())
        {
            StopGaze();
            return;
        }

        nint previousContext = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        if (previousContext == 0)
        {
            CancelGaze();
            return;
        }
        try
        {
            SampleVisibleGaze();
        }
        finally
        {
            SetThreadDpiAwarenessContext(previousContext);
        }
    }

    private static bool IsFullscreen(nint foreground)
    {
        if (foreground == GetShellWindow() || !GetWindowRect(foreground, out var rect))
            return false;
        var screen = Forms.Screen.FromHandle(foreground).Bounds;
        return rect.Left <= screen.Left && rect.Top <= screen.Top &&
               rect.Right >= screen.Right && rect.Bottom >= screen.Bottom;
    }

    private void SampleVisibleGaze()
    {
        var window = new WindowInteropHelper(this).Handle;
        var center = PetImage.PointToScreen(new Point(PetImage.ActualWidth / 2, PetImage.ActualHeight / 2));
        var pixel = new Drawing.Point((int)Math.Round(center.X), (int)Math.Round(center.Y));
        var monitor = Forms.Screen.FromHandle(window).Bounds;
        var foreground = GetForegroundWindow();
        // Only test the pet center for occlusion and the foreground rectangle for fullscreen.
        // A secure desktop has no usable foreground or cursor. Never enumerate windows.
        if (foreground == 0 || WindowFromPoint(pixel) != window ||
            (foreground != window && IsFullscreen(foreground)))
        {
            CancelGaze();
            return;
        }

        if (!GetCursorPos(out var cursor))
        {
            CancelGaze();
            return;
        }

        if (!monitor.Contains(cursor))
        {
            CancelGaze();
            _gaze.LeaveRange();
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var previous = _gaze.Direction;
        var direction = _gaze.Sample(cursor.X - center.X, cursor.Y - center.Y,
            dpi.DpiScaleX, dpi.DpiScaleY, Environment.TickCount64);
        if (direction == previous)
            return;
        if (direction == GazeDirection.None)
        {
            PetImage.Source = _idleSprite;
            StartIdleBlink();
            return;
        }
        PauseIdleBlink();
        // 原圖眼珠 look-1 略向畫面左、look-2 明顯向右；兩者已對齊腳底，不需鏡像。
        PetImage.Source = _idleActionSprites[direction == GazeDirection.Left ? "look-1" : "look-2"];
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();
    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(Drawing.Point point);
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Drawing.Point point);
}
