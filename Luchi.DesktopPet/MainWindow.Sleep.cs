using System.Windows.Threading;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private readonly DispatcherTimer _sleepPhaseTimer = new();

    private void UpdateSleepPhase()
    {
        _sleepPhaseTimer.Stop();
        if (_state != PetState.Sleeping)
            return;
        var (phase, remaining) = _machine.SleepPresentation(_settings.StagedSleepEnabled);
        _poses.Show(phase switch
        {
            SleepPhase.Sitting => _poses.Load(PoseMetrics.SleepySit),
            SleepPhase.Lying => _poses.Load(PoseMetrics.SleepLying),
            _ => _sleepySprite
        });
        if (remaining.HasValue)
        {
            _sleepPhaseTimer.Interval = remaining.Value;
            _sleepPhaseTimer.Start();
        }
    }

    private void SetStagedSleepEnabled(bool enabled)
    {
        _settings.StagedSleepEnabled = enabled;
        _settings.Save();
        if (_state == PetState.Sleeping)
            UpdateSleepPhase();
        else if (!enabled && _state == PetState.Interacting && _machine.Interaction == InteractionKind.WakeUp)
            _poses.Show(_drowsySprite, immediate: true);
    }

    private void PlayWakePose()
    {
        var pose = _poses.TargetPose?.Metrics;
        var finish = new PoseStep(_drowsySprite, SleepPhases.WakeFade, TimeSpan.Zero);
        if (pose == PoseMetrics.SleepLying)
        {
            var sit = new PoseStep(_poses.Load(PoseMetrics.SleepySit), SleepPhases.WakeFade, SleepPhases.WakeHold);
            _poses.Transition(sit, finish);
        }
        else if (pose == PoseMetrics.SleepySit)
            _poses.Transition(finish);
        else
        {
            _poses.Show(_drowsySprite);
            PlayClickAnimation();
        }
    }
}
