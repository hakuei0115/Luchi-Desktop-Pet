using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private readonly ForegroundMonitor _foreground = new();
    private bool _fullscreen;
    private AnimationClock? _breath;
    private bool EffectsActive => MotionPolicy.IsActive(_settings.AnimationEffectsEnabled,
        IsPetWindowAvailable() && _state != PetState.Suspended, _sessionLocked, _fullscreen);

    private void InitializeMotion()
    {
        Loaded += (_, _) => SyncMotionAvailability();
        IsVisibleChanged += (_, _) => SyncMotionAvailability();
        StateChanged += (_, _) => SyncMotionAvailability();
        _foreground.Changed += CheckFullscreen;
        _swingTimer.Tick += SwingTick;
    }

    private void SetAnimationEffectsEnabled(bool enabled)
    {
        _settings.AnimationEffectsEnabled = enabled;
        _settings.Save();
        SyncMotionAvailability();
    }

    private void SyncMotionAvailability()
    {
        if (_settings.AnimationEffectsEnabled && IsPetWindowAvailable() && !_sessionLocked)
        {
            _foreground.Start();
            CheckFullscreen();
        }
        else
        {
            _foreground.Stop();
            _fullscreen = false;
            RefreshMotion();
        }
    }

    private void CheckFullscreen()
    {
        nint window = GetForegroundWindow();
        _foreground.ObserveBounds(window);
        nint previous = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        try
        {
            _fullscreen = window != 0 && IsFullscreen(window);
        }
        finally
        {
            if (previous != 0)
                SetThreadDpiAwarenessContext(previous);
        }
        RefreshMotion();
    }

    private void RefreshMotion()
    {
        SyncSwing();
        bool resuming = !_poses.FadesEnabled && EffectsActive;
        _poses.FadesEnabled = EffectsActive;
        // 只恢復仍在播放的循環。已經結束的摸頭或餵食不補播。
        if (resuming && CurrentActionDialogue == DialogueKind.Stargaze)
            _poses.PlayParticles(ParticleKind.Stars);
        if (!EffectsActive)
        {
            WalkMotion.Reset(StepScale);
            ResetPetScale();
            _bubbles.Settle();
        }
        RefreshBreathing();
    }

    private void RefreshBreathing()
    {
        var pose = _poses.TargetPose?.Metrics;
        var period = MotionPolicy.Breathing(_state, _machine.Interaction,
            pose == PoseMetrics.SitRest || pose == PoseMetrics.ProneRest);
        if (!EffectsActive || period == null || _returningSwing)
        {
            StopBreathing();
            return;
        }

        // WPF 以 PetImage 的局部座標判定點擊。按住時固定比例，放開後再繼續。
        if (_isPressPending)
        {
            _breath?.Controller!.Pause();
            return;
        }
        if (_breath != null)
        {
            _breath.Controller!.Resume();
            return;
        }

        var cycle = new DoubleAnimation(1, 1 + MotionSettings.BreathDepth, period.Value / 2)
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Timeline.SetDesiredFrameRate(cycle, MotionSettings.BreathFramesPerSecond);
        _breath = cycle.CreateClock();
        BreathScale.ApplyAnimationClock(ScaleTransform.ScaleYProperty, _breath);
    }

    private void StopBreathing()
    {
        if (_breath == null)
            return;
        _breath.Controller!.Remove();
        BreathScale.ApplyAnimationClock(ScaleTransform.ScaleYProperty, null);
        _breath = null;
    }
}
