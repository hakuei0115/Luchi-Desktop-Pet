using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

// 視窗端：狀態規則在 PetStateMachine，這裡只負責狀態進出時的實際動作
// （圖片、氣泡、計時器），以及把滑鼠與計時器事件轉交給狀態機。
// 各計時器的回呼在動作前會先確認目前狀態。
public partial class MainWindow : IPetHost
{
    private static readonly TimeSpan ClickReactionDuration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan WaveDuration = TimeSpan.FromSeconds(2.5);
    private static readonly TimeSpan AngryDuration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ChatDuration = TimeSpan.FromSeconds(4);

    private readonly PetDialogue _dialogue = new(Random.Shared.Next);
    private readonly DispatcherTimer _chatterTimer = new();

    private readonly DispatcherTimer _interactionTimer = new();
    private readonly DispatcherTimer _sleepTimer = new();
    private readonly DispatcherTimer _hourlyWaveTimer = new()
    {
        Interval = TimeSpan.FromSeconds(20)
    };

    private PetStateMachine _machine = null!;

    private PetState _state => _machine.State;

    private bool _isPressPending
    {
        get => _machine.IsPressPending;
        set => _machine.IsPressPending = value;
    }

    private void InitializePetState()
    {
        // 沒有點擊或拖曳超過 IdleLadder 的門檻，依序進入 Reading、Sad、Sleeping
        // （預設 1、3、5 分鐘）。3 秒內點擊 5 次就生氣。
        // 揮手時機：第一次顯示、每次從隱藏或最小化叫回、每個整點（只在 Idle 時）。
        // 叫醒後不揮手，避免與「唔…主人？」重疊。
        _machine = new PetStateMachine(
            this,
            new SystemPetClock(),
            IdleLadder.Default,
            new ClickReactionPolicy(
                threshold: 5,
                window: TimeSpan.FromSeconds(3)),
            new HourlyWavePolicy(DateTime.Now));

        _sleepPhaseTimer.Tick += (_, _) => UpdateSleepPhase();
        InitializeIdleActions();
        InitializeGaze();
        InitializeCare();
        InitializeAbsence();

        _interactionTimer.Tick += InteractionTimer_Tick;
        _sleepTimer.Tick += SleepTimer_Tick;
        _hourlyWaveTimer.Tick += (_, _) => _machine.HourlyWaveTick();
        _hourlyWaveTimer.Start();

        _chatterTimer.Tick += (_, _) =>
        {
            _machine.ChatterTick();
            ScheduleChatter();
        };
        ScheduleChatter();

        Loaded += (_, _) => _machine.SyncWindowAvailability();
        IsVisibleChanged += (_, _) => _machine.SyncWindowAvailability();
        StateChanged += (_, _) => _machine.SyncWindowAvailability();
        ContentRendered += (_, _) => _machine.ContentRendered();
    }

    // 依設定的頻率安排下一次自言自語；關閉時停止。
    private void ScheduleChatter()
    {
        _chatterTimer.Stop();

        if (_settings.ChatterIntervalSeconds is not var (min, max))
        {
            return;
        }

        _chatterTimer.Interval = TimeSpan.FromSeconds(
            min + Random.Shared.NextDouble() * (max - min));
        _chatterTimer.Start();
    }

    private bool IsPetWindowAvailable() =>
        IsLoaded && IsVisible && WindowState == WindowState.Normal;

    bool IPetHost.IsWindowAvailable => IsPetWindowAvailable();

    bool IPetHost.TryStartRestWalk() => TryStartRestWalk();

    void IPetHost.ExitState(PetState state) => ExitState(state);

    void IPetHost.EnterState(PetState state, InteractionKind interaction) =>
        EnterState(state, interaction);

    private void TransitionTo(
        PetState next,
        InteractionKind interaction = InteractionKind.Click) =>
        _machine.TransitionTo(next, interaction);

    private void ExitState(PetState state)
    {
        StopBreathing();
        _poses.StopParticles();
        if (state != PetState.Dragging)
            StopSwing();
        // 下一個狀態接續當下畫面。此處若先 Cancel 或寫回 Idle，連切會閃一下。
        _contextLineVisible = false;
        StopAbsencePresentation();
        switch (state)
        {
            case PetState.Idle:
                StopGaze(restoreImage: false);
                PauseIdleBlink(restoreImage: false);
                _roamingTimer.Stop();
                _sleepTimer.Stop();
                _idleActionTimer.Stop();
                break;

            case PetState.Reading:
                _sleepTimer.Stop();
                break;

            case PetState.Sad:
                _sleepTimer.Stop();
                HideSpeechBubble();
                break;

            case PetState.Walking:
                _roamingTimer.Stop();
                _roamingMotion = null;
                _roamingClock.Reset();
                StopWalkAnimation(restoreImage: false);
                break;

            case PetState.Interacting:
                _interactionTimer.Stop();
                _actionFrameTimer.Stop();
                HideSpeechBubble();
                ResetPetScale();
                break;

            case PetState.Falling:
                ExitFalling();
                break;

            case PetState.Sleeping:
                _sleepPhaseTimer.Stop();
                break;

            case PetState.Dragging:
            case PetState.Suspended:
                break;
        }
    }

    private void EnterState(PetState state, InteractionKind interaction)
    {
        switch (state)
        {
            case PetState.Idle:
                _poses.Show(_idleSprite, immediate: _isPressPending);
                ResetPetScale();
                StartIdleBlink();
                StartGaze();
                StartRoamingCountdown();
                StartSleepCountdown();
                StartIdleActionCountdown();
                if (_greetAfterDrag)
                {
                    _greetAfterDrag = false;
                    TransitionTo(PetState.Interacting, InteractionKind.ReturnGreeting);
                }
                break;

            case PetState.Reading:
                _poses.Show(_readingSprite);
                ResetPetScale();
                StartSleepCountdown();
                break;

            case PetState.Sad:
                _poses.Show(_sadSprite);
                ResetPetScale();
                ShowSpeechBubble(_dialogue.Pick(DialogueKind.Sad));
                StartSleepCountdown();
                break;

            case PetState.Walking:
                EnterWalking();
                break;

            case PetState.Sleeping:
                UpdateSleepPhase();
                ResetPetScale();
                break;

            case PetState.Interacting:
                EnterInteracting(interaction);
                break;

            case PetState.Dragging:
                _greetAfterDrag = _machine.ReturningInteraction && CanShowContext;
                ShowDraggedPose();
                ResetPetScale();
                break;

            case PetState.Falling:
                EnterFalling();
                break;

            case PetState.Suspended:
                _greetAfterDrag = false;
                EndPress();
                _poses.Show(_idleSprite, immediate: true);
                ResetPetScale();
                break;
        }
        RefreshMotion();
        ScheduleAbsence();
    }

    private void EnterInteracting(InteractionKind interaction)
    {
        switch (interaction)
        {
            case InteractionKind.Click:
                _poses.Show(_machine.NaturalTouch ? _surprisedSprite : _happySprite);
                PlayClickAnimation();
                ShowContextLine(_care.ClickLine(), _machine.ReturningInteraction);
                ApplyTouchMood(interaction);
                _interactionTimer.Interval = ClickReactionDuration;
                break;

            case InteractionKind.HeadPat:
                // 閉上眼睛微笑，享受被摸頭。
                _poses.Show(_machine.NaturalTouch ? _happySprite : _idleBlinkFrames[2].Image);
                PlayClickAnimation();
                ShowContextLine(DialogueKind.HeadPat, _machine.ReturningInteraction);
                ApplyTouchMood(interaction);
                _interactionTimer.Interval = ClickReactionDuration;
                break;

            case InteractionKind.ReturnGreeting:
                _poses.Show(_idleSprite);
                _contextLineVisible = true;
                ShowSpeechBubble(_dialogue.Pick(DialogueKind.WelcomeBack));
                _interactionTimer.Interval = ClickReactionDuration;
                break;

            case InteractionKind.Seeking:
                ShowSeeking();
                _interactionTimer.Interval = SeekDuration;
                break;

            case InteractionKind.IdleAction:
                PlayIdleAction();
                break;

            case InteractionKind.EdgePeek:
                PlayEdgePeek();
                break;

            case InteractionKind.Feeding:
                PlayFeeding();
                break;

            case InteractionKind.Landing:
                PlayLanding();
                break;

            case InteractionKind.Chat:
                _poses.Show(_idleSprite);
                ResetPetScale();
                ShowContextLine(_care.ChatLine(Random.Shared.NextDouble()), false);
                _interactionTimer.Interval = ChatDuration;
                break;

            case InteractionKind.Wave:
                _poses.Show(_waveSprite);
                ResetPetScale();
                _interactionTimer.Interval = WaveDuration;
                break;

            case InteractionKind.WakeUp:
                PlayWakePose();
                ShowContextLine(DialogueKind.WakeUp, _machine.ReturningInteraction);
                _interactionTimer.Interval = ClickReactionDuration;
                break;

            case InteractionKind.Angry:
                _poses.Show(_angrySprite);
                PlayClickAnimation();
                ShowSpeechBubble(_dialogue.Pick(DialogueKind.Angry));
                ApplyTouchMood(interaction);
                _interactionTimer.Interval = AngryDuration;
                break;
        }

        // 連續點擊時重算到期時間。
        if (EffectsActive)
            _poses.PlayParticles(ParticlePlan.For(interaction, _fedFood, _feedResult,
                _poses.TargetPose?.Metrics == PoseMetrics.Stargaze));
        _interactionTimer.Stop();
        _interactionTimer.Start();
    }

    private void InteractionTimer_Tick(object? sender, EventArgs e)
    {
        if (!_machine.InteractionTimerElapsed())
        {
            _interactionTimer.Stop();
        }
    }

    // Idle、Reading、Sad：依距離上次互動的時間計算還要多久進入下一階。
    private void StartSleepCountdown()
    {
        TimeSpan remaining = _machine.SleepCountdownRemaining();

        _sleepTimer.Stop();
        _sleepTimer.Interval = remaining > TimeSpan.Zero
            ? remaining
            : TimeSpan.FromMilliseconds(1);
        _sleepTimer.Start();
    }

    private void SleepTimer_Tick(object? sender, EventArgs e)
    {
        _sleepTimer.Stop();

        if (_machine.SleepTimerElapsed() == SleepTickResult.Recount)
        {
            StartSleepCountdown();
        }
    }

    private void ShowSpeechBubble(string text) => _bubbles.Show(text, EffectsActive);

    private void HideSpeechBubble(bool immediate = false) => _bubbles.Hide(!immediate && EffectsActive);

    // 以下為滑鼠事件。按下到判定點擊或拖曳之間，沿用 _isPressPending 暫停漫遊。

    private void PetImage_MouseLeftButtonDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        _pressedPose = _poses.CurrentPose;
        if (_pressedPose != null && _pressedPose.Hit(e.GetPosition(PetImage)) == null)
            return;

        e.Handled = true;

        StopAbsencePresentation();
        _greetAfterDrag = false;
        _pressStartPosition = e.GetPosition(this);
        _machine.PressStarted(PetImage.CaptureMouse());
        RefreshBreathing();
        if (_isPressPending && _state == PetState.Idle)
            StopGaze();
        else if (!_isPressPending)
            ScheduleAbsence();
    }

    private void PetImage_MouseMove(
        object sender,
        MouseEventArgs e)
    {
        if (!_isPressPending)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            FinishPressWithoutClick();
            return;
        }

        if (!HasReachedDragThreshold(e.GetPosition(this)))
        {
            return;
        }

        e.Handled = true;

        EndPress();
        DragPet();
    }

    private void PetImage_MouseLeftButtonUp(
        object sender,
        MouseButtonEventArgs e)
    {
        if (!_isPressPending)
        {
            return;
        }

        e.Handled = true;

        bool stayedWithinThreshold =
            !HasReachedDragThreshold(e.GetPosition(this));

        Point released = e.GetPosition(PetImage);
        TouchZone? zone = _pressedPose != null
            ? _pressedPose.Hit(released)
            : new Rect(PetImage.RenderSize).Contains(released)
                ? PetTouch.Classify(released.Y, PetImage.RenderSize.Height)
                : null;

        EndPress();

        if (stayedWithinThreshold && zone.HasValue)
        {
            _machine.Clicked(zone.Value);
        }
        else
        {
            FinishPressWithoutClick();
        }
    }

    private void PetImage_LostMouseCapture(
        object sender,
        MouseEventArgs e)
    {
        if (_isPressPending)
        {
            _isPressPending = false;
            FinishPressWithoutClick();
        }
    }

    private void FinishPressWithoutClick()
    {
        EndPress();
        _machine.PressEndedWithoutClick();
        ScheduleAbsence();
    }

    private void SetDraggedPoseEnabled(bool enabled)
    {
        _settings.DraggedPoseEnabled = enabled;
        _settings.Save();
        if (_state == PetState.Dragging)
        {
            ShowDraggedPose();
            SyncSwing();
        }
    }

    private void ShowDraggedPose() =>
        _poses.Show(_settings.DraggedPoseEnabled ? _poses.Load(PoseMetrics.Dragged) : _surprisedSprite,
            immediate: true);

    private void DragPet()
    {
        if (Mouse.LeftButton != MouseButtonState.Pressed)
        {
            FinishPressWithoutClick();
            return;
        }

        _machine.DragStarted();

        try
        {
            DragMove();
        }
        finally
        {
            EndPress();
            _machine.DragEnded();
        }
    }
}
