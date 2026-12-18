using System.Diagnostics;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Luchi.DesktopPet;

// 地面與掉落：露希站在工作列上緣（工作區下緣往下延伸腳底留白），
// 被拖到半空中放開後，受重力掉回地面。規則在 GroundGeometry。
public partial class MainWindow
{
    private static readonly TimeSpan FallFrameInterval = TimeSpan.FromMilliseconds(16);

    private readonly DispatcherTimer _fallTimer = new();
    private FallMotion? _fall;

    // 視窗下緣到腳底的透明留白（實體像素）。dpiScale 是 Windows 縮放比例。
    private int FootGapPx(double dpiScale) =>
        (int)Math.Round(PetSizing.FootGapBelowDip * SizeFactor * dpiScale);

    // 螢幕的「地面」區域：工作區下緣往下延伸腳底留白。
    private Drawing.Rectangle GroundAreaOf(Forms.Screen screen, double dpiScale) =>
        GroundGeometry.GroundArea(screen.WorkingArea, FootGapPx(dpiScale));

    private void InitializeFall()
    {
        _fallTimer.Interval = FallFrameInterval;
        _fallTimer.Tick += FallTimer_Tick;
    }

    bool IPetHost.TryStartFall() => TryStartFall();

    // 實體座標：以 PerMonitorAwareV2 取得視窗位置與螢幕，離地面太遠就準備掉落。
    private bool TryStartFall() => InspectGround(PrepareFall);

    private bool IsOnGround() => InspectGround((bounds, screen) =>
    {
        var ground = GroundAreaOf(screen, bounds.Width / ActualWidth);
        return Math.Abs(bounds.Top - GroundGeometry.GroundTop(bounds, ground)) <= GroundGeometry.LandedTolerance;
    });

    private bool InspectGround(Func<Drawing.Rectangle, Forms.Screen, bool> inspect)
    {
        if (!IsPetWindowAvailable())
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
            return inspect(bounds, Forms.Screen.FromHandle(window));
        }
        finally
        {
            SetThreadDpiAwarenessContext(previousContext);
        }
    }

    // 呼叫端已在 PerMonitorAwareV2 下。離地面太遠就設定掉落路線並回傳 true。
    private bool PrepareFall(Drawing.Rectangle bounds, Forms.Screen screen)
    {
        double dpiScale = bounds.Width / ActualWidth;
        Drawing.Rectangle ground = GroundAreaOf(screen, dpiScale);

        if (!GroundGeometry.IsAboveGround(bounds, ground))
        {
            return false;
        }

        _fall = new FallMotion(
            bounds.Left,
            bounds.Top,
            GroundGeometry.GroundTop(bounds, ground),
            GroundGeometry.Gravity * dpiScale * SizeFactor,
            Stopwatch.GetTimestamp());
        return true;
    }

    private void EnterFalling()
    {
        _poses.Show(_surprisedSprite, immediate: true);
        ResetPetScale();
        _fallTimer.Start();
    }

    // 落地動畫：維持驚訝的臉，身體以腳底為軸壓扁（變矮變寬），再彈回去並稍微過頭，最後回到原樣。
    private static readonly TimeSpan LandingDuration = TimeSpan.FromMilliseconds(320);

    private void PlayLanding()
    {
        HideSpeechBubble();
        ResetPetScale();
        _poses.Show(_surprisedSprite, immediate: true);
        // 落地狀態有自己的期限，關閉擠壓效果不會提早回到待機。
        _interactionTimer.Interval = LandingDuration;
        if (!EffectsActive)
            return;

        static DoubleAnimationUsingKeyFrames Keys(double squash, double overshoot) => new()
        {
            FillBehavior = FillBehavior.Stop,
            KeyFrames =
            {
                new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))),
                new EasingDoubleKeyFrame(squash, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80)), new QuadraticEase { EasingMode = EasingMode.EaseOut }),
                new EasingDoubleKeyFrame(overshoot, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(200)), new QuadraticEase { EasingMode = EasingMode.EaseOut }),
                new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320)), new QuadraticEase { EasingMode = EasingMode.EaseInOut })
            }
        };

        PetScale.BeginAnimation(ScaleTransform.ScaleYProperty, Keys(0.84, 1.03));
        PetScale.BeginAnimation(ScaleTransform.ScaleXProperty, Keys(1.08, 0.99));
    }

    private void ExitFalling()
    {
        _fallTimer.Stop();
        _fall = null;
    }

    private void FallTimer_Tick(object? sender, EventArgs e)
    {
        if (_state != PetState.Falling || _fall is not { } fall)
        {
            _fallTimer.Stop();
            return;
        }

        double elapsed = Stopwatch.GetElapsedTime(fall.StartTimestamp).TotalSeconds;
        int top = GroundGeometry.FallTop(fall.StartTop, fall.GroundTop, elapsed, fall.Gravity);

        nint window = new WindowInteropHelper(this).Handle;
        nint previousContext = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        bool moved;

        try
        {
            moved = SetWindowPos(window, 0, fall.Left, top, 0, 0,
                SwpNoSize | SwpNoZOrder | SwpNoActivate);
        }
        finally
        {
            if (previousContext != 0)
            {
                SetThreadDpiAwarenessContext(previousContext);
            }
        }

        if (!moved || top >= fall.GroundTop)
        {
            _machine.FallLanded();
        }
    }

    private readonly record struct FallMotion(
        int Left, int StartTop, int GroundTop, double Gravity, long StartTimestamp);
}
