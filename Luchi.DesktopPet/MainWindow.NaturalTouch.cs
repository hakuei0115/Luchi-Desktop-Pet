using System.Windows.Threading;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private static readonly TimeSpan SeekDuration = TimeSpan.FromSeconds(3);
    private readonly DispatcherTimer _absenceTimer = new();
    private bool _dreaming;

    private void InitializeAbsence()
    {
        _machine.SetNaturalTouch(_settings.NaturalTouchEnabled);
        _absenceTimer.Tick += AbsenceTimerTick;
    }

    private void SetNaturalTouchEnabled(bool enabled)
    {
        if (!enabled)
        {
            StopAbsencePresentation();
            if (_state == PetState.Interacting && _machine.Interaction is
                InteractionKind.Click or InteractionKind.HeadPat or InteractionKind.Angry or InteractionKind.Seeking)
                _machine.InteractionTimerElapsed();
        }
        _machine.SetNaturalTouch(enabled);
        _settings.NaturalTouchEnabled = enabled;
        _settings.Save();
        ScheduleAbsence();
    }

    private void ApplyTouchMood(InteractionKind kind)
    {
        if (_machine.NaturalTouch)
        {
            if (_care.ApplyNaturalTouch(kind, Environment.TickCount64))
                SaveCare();
            return;
        }
        switch (kind)
        {
            case InteractionKind.Click: _care.Clicked(); break;
            case InteractionKind.HeadPat: _care.HeadPatted(); break;
            case InteractionKind.Angry: _care.Annoyed(); break;
        }
        SaveCare();
    }

    private void ScheduleAbsence()
    {
        _absenceTimer.Stop();
        if (!_machine.NaturalTouch || _isPressPending || !IsPetWindowAvailable() ||
            _state is not (PetState.Idle or PetState.Sleeping))
            return;
        if (_machine.Absence.Remaining(Environment.TickCount64) is long ms)
        {
            _absenceTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, ms));
            _absenceTimer.Start();
        }
    }

    private void StopAbsencePresentation()
    {
        _absenceTimer.Stop();
        if (_dreaming)
        {
            _dreaming = false;
            PetImage.Source = _sleepySprite;
            HideSpeechBubble();
        }
    }

    private void ShowSeeking()
    {
        PetImage.Source = _sadSprite;
        if (_settings.ChatterFrequency != ChatterFrequency.Off)
            ShowSpeechBubble(_dialogue.Pick(DialogueKind.Seeking));
    }

    private void AbsenceTimerTick(object? sender, EventArgs args)
    {
        _absenceTimer.Stop();
        if (_dreaming)
        {
            StopAbsencePresentation();
            return;
        }
        if (!_machine.NaturalTouch || _isPressPending || !IsPetWindowAvailable() ||
            _state is not (PetState.Idle or PetState.Sleeping))
            return;
        if (!_machine.Absence.TryRemind(Environment.TickCount64))
        {
            ScheduleAbsence();
            return;
        }
        if (_state == PetState.Sleeping)
        {
            // A dream borrows only the image and bubble. Sleep, feeding and wake-up keep their rules.
            _dreaming = true;
            ShowSeeking();
            _absenceTimer.Interval = SeekDuration;
            _absenceTimer.Start();
        }
        else
        {
            TransitionTo(PetState.Interacting, InteractionKind.Seeking);
        }
    }
}
