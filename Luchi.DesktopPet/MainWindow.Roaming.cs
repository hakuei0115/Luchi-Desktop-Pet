using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private static readonly TimeSpan RoamingIdleDelay = TimeSpan.FromSeconds(10);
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

    private void InitializeRoaming()
    {
        InitializeWalkAnimation();
        _roamingTimer.Tick += RoamingTimer_Tick;
        ContentRendered += (_, _) =>
        {
            if (!_roamingTimer.IsEnabled)
            {
                ScheduleRoaming();
            }
        };
        IsVisibleChanged += (_, _) => ScheduleRoaming();
        StateChanged += (_, _) => ScheduleRoaming();
    }

    private bool IsRoamingWindowAvailable() =>
        IsLoaded && IsVisible && WindowState == WindowState.Normal;

    private bool CanRoam() =>
        IsRoamingWindowAvailable() && !_isDraggingPet &&
        !(PetImage.IsMouseCaptured && Mouse.LeftButton == MouseButtonState.Pressed) &&
        !_bubbleTimer.IsEnabled && !ReferenceEquals(PetImage.Source, _happySprite);

    private void ScheduleRoaming()
    {
        StopRoaming();

        if (IsRoamingWindowAvailable())
        {
            _roamingTimer.Interval = RoamingIdleDelay;
            _roamingTimer.Start();
        }
    }

    private void StopRoaming()
    {
        _roamingTimer.Stop();
        _roamingMotion = null;
        _roamingClock.Reset();
        StopWalkAnimation();
    }

    private void ResumeIdleActivities()
    {
        ScheduleRoaming();
        ScheduleIdleBlink();
    }

    private void RoamingTimer_Tick(object? sender, EventArgs e)
    {
        if (!CanRoam())
        {
            ScheduleRoaming();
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

        if (_roamingMotion is not { } motion)
        {
            double scale = bounds.Width / ActualWidth;
            int distance = (int)Math.Round(Random.Shared.Next(MinRoamingDistance, MaxRoamingDistance + 1) * scale);
            int minimumDistance = (int)Math.Round(MinRoamingDistance * scale);
            int targetX = SelectRoamingTarget(bounds, workArea, distance, minimumDistance, Random.Shared.Next(2) == 0);
            int targetY = Math.Clamp(bounds.Top, workArea.Top, workArea.Bottom - bounds.Height);
            var destination = new Drawing.Point(targetX, targetY);

            if (destination == bounds.Location)
            {
                ScheduleRoaming();
                return;
            }

            PauseIdleBlink();
            if (destination.X != bounds.Left)
            {
                StartWalkAnimation(destination.X > bounds.Left);
            }

            double travelDistance = double.Hypot(targetX - bounds.Left, targetY - bounds.Top);
            double duration = travelDistance / (RoamingSpeed * scale);
            _roamingMotion = new RoamingMotion(bounds, destination, duration, screen.DeviceName);
            _roamingClock.Restart();
            _roamingTimer.Interval = RoamingFrameInterval;
            return;
        }

        double progress = Math.Min(1, _roamingClock.Elapsed.TotalSeconds / motion.DurationSeconds);
        int x = (int)Math.Round(motion.Start.Left + (motion.Destination.X - motion.Start.Left) * progress);
        int y = (int)Math.Round(motion.Start.Top + (motion.Destination.Y - motion.Start.Top) * progress);
        var next = new Drawing.Point(x, y);
        if (screen.DeviceName != motion.MonitorName || bounds.Size != motion.Start.Size ||
            !IsRoamingStepAllowed(bounds, workArea, next, motion.Destination))
        {
            ResumeIdleActivities();
            return;
        }

        if (next != bounds.Location && !SetWindowPos(window, 0, x, y, 0, 0,
            SwpNoSize | SwpNoZOrder | SwpNoActivate))
        {
            ResumeIdleActivities();
            return;
        }

        if (progress >= 1)
        {
            ResumeIdleActivities();
        }
    }

    private void RetryRoaming()
    {
        if (_roamingMotion is null)
        {
            ScheduleRoaming();
        }
        else
        {
            ResumeIdleActivities();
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
