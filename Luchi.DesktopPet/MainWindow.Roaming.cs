using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using System.Windows.Interop;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    // 待機多久後嘗試漫遊與走路速度由 _settings 決定。
    // 每次走路有機會在途中停下來一次，站著不動 1～2 秒再繼續。
    private const double WalkPauseChance = 0.3;
    private const double MinWalkPauseSeconds = 1;
    private const double MaxWalkPauseSeconds = 2;
    // 換方向時正面站著的時間（轉身）。
    private static readonly TimeSpan TurnPause = TimeSpan.FromMilliseconds(220);
    private const double MinWalkPauseProgress = 0.3;
    private const double MaxWalkPauseProgress = 0.7;
    private static readonly TimeSpan RoamingFrameInterval = TimeSpan.FromMilliseconds(16);
    private const int MinRoamingDistance = 120;
    private const int MaxRoamingDistance = 220;
    // 偶爾走很遠的機率；久未互動前走到休息地點時，容許的水平誤差（邏輯像素）。
    private const double FarRoamingChance = 0.25;
    private const int RestSpotTolerance = 12;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private static readonly nint PerMonitorAwareV2 = new(-4);

    private readonly DispatcherTimer _roamingTimer = new();
    private readonly Stopwatch _roamingClock = new();
    private RoamingMotion? _roamingMotion;
    // 目前這趟是不是走去休息地點（走到角落不做邊緣反應）。
    private bool _walkIsRest;
    // 途中停頓：預定停下的進度（無則為 -1）、是否正在停頓、停頓開始時間與長度。
    private double _walkPauseAt = -1;
    private bool _walkPaused;
    private long _walkPauseStarted;
    private TimeSpan _walkPauseDuration;

    private void InitializeRoaming()
    {
        InitializeWalkAnimation();
        InitializeFall();
        _roamingTimer.Tick += RoamingTimer_Tick;
    }

    // Idle：開始倒數，到期後嘗試漫遊。
    private void StartRoamingCountdown()
    {
        _roamingTimer.Stop();
        var (minSeconds, maxSeconds) = _settings.RoamingIdleSeconds;

        _roamingTimer.Interval = TimeSpan.FromSeconds(
            Random.Shared.NextDouble() * (maxSeconds - minSeconds) +
            minSeconds);
        _roamingTimer.Start();
    }

    private bool CanRoam() =>
        _settings.RoamingEnabled &&
        _state == PetState.Idle &&
        !_isPressPending &&
        IsPetWindowAvailable();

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
            bool movingRight = motion.Destination.X > motion.Start.Left;
            if (_lastWalkFacingRight is bool last && last != movingRight)
            {
                // 換方向：先正面站一下（轉身），再往新方向走。路程計時暫停，沿用途中停頓的恢復流程。
                PauseIdleBlink();
                _isWalking = true;
                PetImage.Source = _idleSprite;
                _walkPaused = true;
                _walkPauseStarted = Stopwatch.GetTimestamp();
                _walkPauseDuration = TurnPause;
                _roamingClock.Stop();
                WalkMotion.Turn(StepScale, EffectsActive);
            }
            else
            {
                StartWalkAnimation(movingRight);
            }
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
        double scale = bounds.Width / ActualWidth;
        // 漫遊在「地面」區域內：工作區下緣往下延伸腳底留白，腳底剛好踩在工作列上緣。
        Drawing.Rectangle workArea = GroundAreaOf(screen, scale);

        if (!RoamingGeometry.CanRoamWithinWorkArea(bounds, workArea))
        {
            RetryRoaming();
            return;
        }

        if (_state == PetState.Idle)
        {
            // 不在地面上（例如工作列改變）：先掉下去，再繼續漫遊。
            if (PrepareFall(bounds, screen))
            {
                TransitionTo(PetState.Falling);
                return;
            }

            bool isFar = Random.Shared.NextDouble() < FarRoamingChance;
            double sizedScale = scale * SizeFactor;
            int distance = RoamingGeometry.ChooseRoamingDistance(
                isFar, Random.Shared.NextDouble(), MinRoamingDistance, MaxRoamingDistance, sizedScale, workArea.Width);
            int minimumDistance = (int)Math.Round(MinRoamingDistance * sizedScale);
            int targetX = RoamingGeometry.SelectRoamingTarget(bounds, workArea, distance, minimumDistance, Random.Shared.Next(2) == 0);
            int targetY = Math.Clamp(bounds.Top, workArea.Top, workArea.Bottom - bounds.Height);
            var destination = new Drawing.Point(targetX, targetY);

            if (destination == bounds.Location)
            {
                StartRoamingCountdown();
                return;
            }

            double travelDistance = double.Hypot(targetX - bounds.Left, targetY - bounds.Top);
            double duration = travelDistance / (_settings.WalkSpeedPixelsPerSecond * PetContextPolicy.WalkSpeed(_settings.ContextualBehaviorEnabled, _care) * scale * SizeFactor);
            _roamingMotion = new RoamingMotion(bounds, destination, duration, screen.DeviceName);
            _walkIsRest = false;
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
            !RoamingGeometry.IsRoamingStepAllowed(bounds, workArea, next, motion.Destination))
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
            if (!TryReactToEdge(workArea, motion.Destination, bounds.Width))
            {
                TransitionTo(PetState.Idle);
            }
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

    // 久未互動、要開始看書之前：走到離她近的那側底部角落。
    // 已經在那裡、漫遊關閉或視窗不可用時回傳 false，就地休息。
    private bool TryStartRestWalk()
    {
        if (!_settings.RoamingEnabled || !IsPetWindowAvailable())
        {
            return false;
        }

        nint window = new WindowInteropHelper(this).Handle;
        nint previousContext = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        if (previousContext == 0)
        {
            return false;
        }

        try
        {
            if (!GetWindowRect(window, out NativeRect rect) || ActualWidth <= 0)
            {
                return false;
            }

            var bounds = Drawing.Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            Forms.Screen screen = Forms.Screen.FromHandle(window);
            double scale = bounds.Width / ActualWidth;
            Drawing.Rectangle workArea = GroundAreaOf(screen, scale);

            if (!RoamingGeometry.CanRoamWithinWorkArea(bounds, workArea))
            {
                return false;
            }

            Drawing.Point target = RoamingGeometry.SelectRestTarget(bounds, workArea);
            if (RoamingGeometry.IsAtRestSpot(bounds, target, (int)Math.Round(RestSpotTolerance * scale)))
            {
                return false;
            }

            double travelDistance = double.Hypot(target.X - bounds.Left, target.Y - bounds.Top);
            double duration = travelDistance / (_settings.WalkSpeedPixelsPerSecond * PetContextPolicy.WalkSpeed(_settings.ContextualBehaviorEnabled, _care) * scale * SizeFactor);
            _roamingMotion = new RoamingMotion(bounds, target, duration, screen.DeviceName);
            _walkIsRest = true;
            return true;
        }
        finally
        {
            SetThreadDpiAwarenessContext(previousContext);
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
