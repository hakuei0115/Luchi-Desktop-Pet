using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using System.Windows.Interop;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    // 待機多久後嘗試漫遊：在範圍內隨機。
    private const double MinRoamingIdleSeconds = 8;
    private const double MaxRoamingIdleSeconds = 20;
    // 每次走路有機會在途中停下來一次，站著不動 1～2 秒再繼續。
    private const double WalkPauseChance = 0.3;
    private const double MinWalkPauseSeconds = 1;
    private const double MaxWalkPauseSeconds = 2;
    private const double MinWalkPauseProgress = 0.3;
    private const double MaxWalkPauseProgress = 0.7;
    private static readonly TimeSpan RoamingFrameInterval = TimeSpan.FromMilliseconds(16);
    private const int MinRoamingDistance = 120;
    private const int MaxRoamingDistance = 220;
    private const int RoamingSpeed = 90;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private static readonly nint PerMonitorAwareV2 = new(-4);

    private readonly DispatcherTimer _roamingTimer = new();
    private readonly Stopwatch _roamingClock = new();
    private RoamingMotion? _roamingMotion;
    // 途中停頓：預定停下的進度（無則為 -1）、是否正在停頓、停頓開始時間與長度。
    private double _walkPauseAt = -1;
    private bool _walkPaused;
    private long _walkPauseStarted;
    private TimeSpan _walkPauseDuration;

    private void InitializeRoaming()
    {
        InitializeWalkAnimation();
        _roamingTimer.Tick += RoamingTimer_Tick;
    }

    // Idle：開始倒數，到期後嘗試漫遊。
    private void StartRoamingCountdown()
    {
        _roamingTimer.Stop();
        _roamingTimer.Interval = TimeSpan.FromSeconds(
            Random.Shared.NextDouble() *
                (MaxRoamingIdleSeconds - MinRoamingIdleSeconds) +
            MinRoamingIdleSeconds);
        _roamingTimer.Start();
    }

    private bool CanRoam() =>
        _state == PetState.Idle && !_isPressPending && IsPetWindowAvailable();

    // 進入 Walking：_roamingMotion 已由 UpdateRoaming 設定。
    private void EnterWalking()
    {
        if (_roamingMotion is not { } motion)
        {
            TransitionTo(PetState.Idle);
            return;
        }

        _walkPaused = false;
        _walkPauseAt = Random.Shared.NextDouble() < WalkPauseChance
            ? MinWalkPauseProgress +
                Random.Shared.NextDouble() *
                    (MaxWalkPauseProgress - MinWalkPauseProgress)
            : -1;

        _roamingClock.Restart();
        _roamingTimer.Interval = RoamingFrameInterval;
        _roamingTimer.Start();

        if (motion.Destination.X != motion.Start.Left)
        {
            StartWalkAnimation(motion.Destination.X > motion.Start.Left);
        }
    }

    private void RoamingTimer_Tick(object? sender, EventArgs e)
    {
        switch (_state)
        {
            case PetState.Idle:
                if (!CanRoam())
                {
                    StartRoamingCountdown();
                    return;
                }

                break;

            case PetState.Walking:
                break;

            default:
                _roamingTimer.Stop();
                return;
        }

        nint window = new WindowInteropHelper(this).Handle;
        // Use physical screen coordinates for both the work area and the window.
        nint previousContext = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        if (previousContext == 0)
        {
            RetryRoaming();
            return;
        }

        try
        {
            UpdateRoaming(window);
        }
        finally
        {
            SetThreadDpiAwarenessContext(previousContext);
        }
    }

    private void UpdateRoaming(nint window)
    {
        if (!GetWindowRect(window, out NativeRect rect) || ActualWidth <= 0)
        {
            RetryRoaming();
            return;
        }

        var bounds = Drawing.Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        Forms.Screen screen = Forms.Screen.FromHandle(window);
        Drawing.Rectangle workArea = screen.WorkingArea;

        if (!CanRoamWithinWorkArea(bounds, workArea))
        {
            RetryRoaming();
            return;
        }

        if (_state == PetState.Idle)
        {
            double scale = bounds.Width / ActualWidth;
            int distance = (int)Math.Round(Random.Shared.Next(MinRoamingDistance, MaxRoamingDistance + 1) * scale);
            int minimumDistance = (int)Math.Round(MinRoamingDistance * scale);
            int targetX = SelectRoamingTarget(bounds, workArea, distance, minimumDistance, Random.Shared.Next(2) == 0);
            int targetY = Math.Clamp(bounds.Top, workArea.Top, workArea.Bottom - bounds.Height);
            var destination = new Drawing.Point(targetX, targetY);

            if (destination == bounds.Location)
            {
                StartRoamingCountdown();
                return;
            }

            double travelDistance = double.Hypot(targetX - bounds.Left, targetY - bounds.Top);
            double duration = travelDistance / (RoamingSpeed * scale);
            _roamingMotion = new RoamingMotion(bounds, destination, duration, screen.DeviceName);
            TransitionTo(PetState.Walking);
            return;
        }

        if (_roamingMotion is not { } motion)
        {
            TransitionTo(PetState.Idle);
            return;
        }

        // 停頓中：時間到才恢復走路，路程計時（_roamingClock）在停頓期間暫停。
        if (_walkPaused)
        {
            if (Stopwatch.GetElapsedTime(_walkPauseStarted) < _walkPauseDuration)
            {
                return;
            }

            _walkPaused = false;
            _roamingClock.Start();
            StartWalkAnimation(motion.Destination.X > motion.Start.Left);
        }

        double progress = Math.Min(1, _roamingClock.Elapsed.TotalSeconds / motion.DurationSeconds);
        int x = (int)Math.Round(motion.Start.Left + (motion.Destination.X - motion.Start.Left) * progress);
        int y = (int)Math.Round(motion.Start.Top + (motion.Destination.Y - motion.Start.Top) * progress);
        var next = new Drawing.Point(x, y);
        if (screen.DeviceName != motion.MonitorName || bounds.Size != motion.Start.Size ||
            !IsRoamingStepAllowed(bounds, workArea, next, motion.Destination))
        {
            TransitionTo(PetState.Idle);
            return;
        }

        if (next != bounds.Location && !SetWindowPos(window, 0, x, y, 0, 0,
            SwpNoSize | SwpNoZOrder | SwpNoActivate))
        {
            TransitionTo(PetState.Idle);
            return;
        }

        if (progress >= 1)
        {
            TransitionTo(PetState.Idle);
        }
        else if (_walkPauseAt >= 0 && progress >= _walkPauseAt)
        {
            // 走到預定位置：停下來站一下，畫面回到睜眼待機圖。
            _walkPauseAt = -1;
            _walkPaused = true;
            _walkPauseStarted = Stopwatch.GetTimestamp();
            _walkPauseDuration = TimeSpan.FromSeconds(
                MinWalkPauseSeconds +
                Random.Shared.NextDouble() *
                    (MaxWalkPauseSeconds - MinWalkPauseSeconds));
            _roamingClock.Stop();
            StopWalkAnimation();
        }
    }

    private void RetryRoaming()
    {
        if (_state == PetState.Walking)
        {
            TransitionTo(PetState.Idle);
        }
        else
        {
            StartRoamingCountdown();
        }
    }

    private static bool CanRoamWithinWorkArea(Drawing.Rectangle bounds, Drawing.Rectangle workArea) =>
        bounds.Width > 0 && bounds.Width <= workArea.Width && bounds.Height > 0 &&
        bounds.Height <= workArea.Height &&
        workArea.IntersectsWith(bounds);

    private static bool IsRoamingStepAllowed(
        Drawing.Rectangle bounds, Drawing.Rectangle workArea, Drawing.Point next, Drawing.Point destination)
    {
        int leftLimit = workArea.Left;
        int rightLimit = workArea.Right - bounds.Width;
        int topLimit = workArea.Top;
        int bottomLimit = workArea.Bottom - bounds.Height;

        // A partly clipped window can step inward before it fully reenters the work area.
        return workArea.Contains(new Drawing.Rectangle(destination, bounds.Size)) &&
            next.X >= Math.Min(bounds.Left, leftLimit) && next.X <= Math.Max(bounds.Left, rightLimit) &&
            next.Y >= Math.Min(bounds.Top, topLimit) && next.Y <= Math.Max(bounds.Top, bottomLimit);
    }

    private static int SelectRoamingTarget(
        Drawing.Rectangle bounds, Drawing.Rectangle workArea, int distance, int minimumDistance, bool preferLeft)
    {
        int leftLimit = workArea.Left;
        int rightLimit = workArea.Right - bounds.Width;
        if (bounds.Left < leftLimit)
        {
            return Math.Clamp(bounds.Left + distance, leftLimit, rightLimit);
        }

        if (bounds.Left > rightLimit)
        {
            return Math.Clamp(bounds.Left - distance, leftLimit, rightLimit);
        }

        int left = Math.Max(leftLimit, bounds.Left - distance);
        int right = Math.Min(rightLimit, bounds.Left + distance);
        int preferred = preferLeft ? left : right;
        int other = preferLeft ? right : left;
        int available = Math.Abs(preferred - bounds.Left);
        return available < minimumDistance && Math.Abs(other - bounds.Left) > available ? other : preferred;
    }

    private readonly record struct RoamingMotion(
        Drawing.Rectangle Start, Drawing.Point Destination, double DurationSeconds, string MonitorName);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SetThreadDpiAwarenessContext(nint dpiContext);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
}
