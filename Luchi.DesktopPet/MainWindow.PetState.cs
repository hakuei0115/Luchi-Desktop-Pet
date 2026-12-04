using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

// 有限狀態機：所有狀態切換、計時器啟停與畫面更新都經過 TransitionTo。
// 各計時器的回呼在動作前會先確認目前狀態。
public partial class MainWindow
{
    private enum PetState
    {
        // 睜眼待機。計時眨眼與漫遊。
        Idle,
        // 沿路線走路，播放對應方向的影格。
        Walking,
        // 播放互動反應（Happy 與氣泡、揮手），到期後回到 Idle。
        Interacting,
        // 由滑鼠控制視窗位置，顯示 Surprised。
        Dragging,
        // 久未互動的第一階段：自己看書。停止眨眼與漫遊。
        Reading,
        // 久未互動的第二階段：難過並顯示氣泡吸引注意。停止眨眼與漫遊。
        Sad,
        // 久未互動後打瞌睡，只顯示 Sleepy 圖；停止眨眼與漫遊，點擊或拖曳叫醒。
        Sleeping,
        // 視窗隱藏或最小化；所有計時器停止。
        Suspended
    }

    private enum InteractionKind
    {
        Click,
        Wave,
        // 被點擊叫醒。暫以 Happy 代替睡眼惺忪的素材。
        WakeUp,
        // 短時間內連續點擊太多次。
        Angry
    }

    private static readonly TimeSpan ClickReactionDuration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan WaveDuration = TimeSpan.FromSeconds(2.5);
    private static readonly TimeSpan AngryDuration = TimeSpan.FromSeconds(3);
    // 沒有點擊或拖曳超過 IdleLadder 的門檻，依序進入 Reading、Sad、Sleeping
    // （預設 1、3、5 分鐘）。
    private readonly IdleLadder _idleLadder = IdleLadder.Default;
    // 3 秒內點擊 5 次就生氣。
    private readonly ClickReactionPolicy _clickPolicy =
        new(threshold: 5, window: TimeSpan.FromSeconds(3));
    private InteractionKind _interaction;

    private readonly DispatcherTimer _interactionTimer = new();
    private readonly DispatcherTimer _sleepTimer = new();
    // 距離上次互動（滑鼠按下）的時間。漫遊與滑鼠移動不算互動。
    private readonly Stopwatch _inactivityClock = Stopwatch.StartNew();
    private PetState _state = PetState.Suspended;

    // 揮手時機：第一次顯示、每次從隱藏或最小化叫回、每個整點（只在 Idle 時）。
    // 叫醒後不揮手，避免與「唔…主人？」重疊。
    private readonly HourlyWavePolicy _hourlyWave = new(DateTime.Now);
    private readonly DispatcherTimer _hourlyWaveTimer = new()
    {
        Interval = TimeSpan.FromSeconds(20)
    };
    private bool _hasGreeted;

    private void InitializePetState()
    {
        _interactionTimer.Tick += InteractionTimer_Tick;
        _sleepTimer.Tick += SleepTimer_Tick;
        _hourlyWaveTimer.Tick += (_, _) =>
        {
            if (_hourlyWave.ShouldWave(
                    DateTime.Now,
                    canWave: _state == PetState.Idle && !_isPressPending))
            {
                TransitionTo(PetState.Interacting, InteractionKind.Wave);
            }
        };
        _hourlyWaveTimer.Start();

        Loaded += (_, _) => SyncWindowAvailability();
        IsVisibleChanged += (_, _) => SyncWindowAvailability();
        StateChanged += (_, _) => SyncWindowAvailability();

        // 第一次顯示後打招呼；之後叫回時由 SyncWindowAvailability 揮手。
        ContentRendered += (_, _) =>
        {
            SyncWindowAvailability();
            _hasGreeted = true;

            if (_state == PetState.Idle)
            {
                TransitionTo(PetState.Interacting, InteractionKind.Wave);
            }
        };
    }

    private bool IsPetWindowAvailable() =>
        IsLoaded && IsVisible && WindowState == WindowState.Normal;

    private void SyncWindowAvailability()
    {
        bool available = IsPetWindowAvailable();

        if (!available && _state != PetState.Suspended)
        {
            TransitionTo(PetState.Suspended);
        }
        else if (available && _state == PetState.Suspended)
        {
            // 叫回後重新計時，不會立刻睡著；第一次顯示之後的叫回會揮手。
            _inactivityClock.Restart();

            if (_hasGreeted)
            {
                TransitionTo(PetState.Interacting, InteractionKind.Wave);
            }
            else
            {
                TransitionTo(PetState.Idle);
            }
        }
    }

    private void TransitionTo(
        PetState next,
        InteractionKind interaction = InteractionKind.Click)
    {
        if (next != PetState.Suspended && !IsPetWindowAvailable())
        {
            next = PetState.Suspended;
        }

        ExitState(_state);
        _state = next;
        EnterState(next, interaction);
    }

    private void ExitState(PetState state)
    {
        switch (state)
        {
            case PetState.Idle:
                PauseIdleBlink();
                _roamingTimer.Stop();
                _sleepTimer.Stop();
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
                StopWalkAnimation();
                break;

            case PetState.Interacting:
                _interactionTimer.Stop();
                HideSpeechBubble();
                ResetPetScale();
                break;

            case PetState.Dragging:
            case PetState.Sleeping:
            case PetState.Suspended:
                break;
        }
    }

    private void EnterState(PetState state, InteractionKind interaction)
    {
        switch (state)
        {
            case PetState.Idle:
                PetImage.Source = _idleSprite;
                ResetPetScale();
                StartIdleBlink();
                StartRoamingCountdown();
                StartSleepCountdown();
                break;

            case PetState.Reading:
                PetImage.Source = _readingSprite;
                ResetPetScale();
                StartSleepCountdown();
                break;

            case PetState.Sad:
                PetImage.Source = _sadSprite;
                ResetPetScale();
                ShowSpeechBubble("主人…不理我嗎？");
                StartSleepCountdown();
                break;

            case PetState.Walking:
                EnterWalking();
                break;

            case PetState.Sleeping:
                PetImage.Source = _sleepySprite;
                ResetPetScale();
                break;

            case PetState.Interacting:
                EnterInteracting(interaction);
                break;

            case PetState.Dragging:
                PetImage.Source = _surprisedSprite;
                ResetPetScale();
                break;

            case PetState.Suspended:
                EndPress();
                PetImage.Source = _idleSprite;
                ResetPetScale();
                break;
        }
    }

    private void EnterInteracting(InteractionKind interaction)
    {
        _interaction = interaction;

        switch (interaction)
        {
            case InteractionKind.Click:
                PetImage.Source = _happySprite;
                PlayClickAnimation();
                ShowSpeechBubble("主人，怎麼了？");
                _interactionTimer.Interval = ClickReactionDuration;
                break;

            case InteractionKind.Wave:
                PetImage.Source = _waveSprite;
                ResetPetScale();
                _hourlyWave.MarkHandled(DateTime.Now);
                _interactionTimer.Interval = WaveDuration;
                break;

            case InteractionKind.WakeUp:
                PetImage.Source = _happySprite;
                PlayClickAnimation();
                ShowSpeechBubble("唔…主人？");
                _interactionTimer.Interval = ClickReactionDuration;
                break;

            case InteractionKind.Angry:
                PetImage.Source = _angrySprite;
                PlayClickAnimation();
                ShowSpeechBubble("不要一直戳啦！");
                _interactionTimer.Interval = AngryDuration;
                break;
        }

        // 連續點擊時重算到期時間。
        _interactionTimer.Stop();
        _interactionTimer.Start();
    }

    private void InteractionTimer_Tick(object? sender, EventArgs e)
    {
        if (_state == PetState.Interacting)
        {
            TransitionTo(PetState.Idle);
        }
        else
        {
            _interactionTimer.Stop();
        }
    }

    private static IdleStage? ToIdleStage(PetState state) => state switch
    {
        PetState.Idle => IdleStage.Idle,
        PetState.Reading => IdleStage.Reading,
        PetState.Sad => IdleStage.Sad,
        _ => null
    };

    private static PetState ToPetState(IdleStage stage) => stage switch
    {
        IdleStage.Reading => PetState.Reading,
        IdleStage.Sad => PetState.Sad,
        IdleStage.Sleeping => PetState.Sleeping,
        _ => PetState.Idle
    };

    // Idle、Reading、Sad：依距離上次互動的時間計算還要多久進入下一階。
    // 走路期間計時器停止，走完回到 Idle 時重新計算，所以漫遊不會重置計時。
    private void StartSleepCountdown()
    {
        TimeSpan remaining =
            ToIdleStage(_state) is { } stage
                ? _idleLadder.Remaining(stage, _inactivityClock.Elapsed)
                    ?? TimeSpan.Zero
                : TimeSpan.Zero;

        _sleepTimer.Stop();
        _sleepTimer.Interval = remaining > TimeSpan.Zero
            ? remaining
            : TimeSpan.FromMilliseconds(1);
        _sleepTimer.Start();
    }

    private void SleepTimer_Tick(object? sender, EventArgs e)
    {
        _sleepTimer.Stop();

        if (ToIdleStage(_state) is not { } stage ||
            !_idleLadder.TryGetNext(stage, out TimeSpan threshold, out IdleStage next))
        {
            return;
        }

        // 滑鼠按下判定期間或剛互動過，就重新計算剩餘時間。
        if (_isPressPending || _inactivityClock.Elapsed < threshold)
        {
            StartSleepCountdown();
            return;
        }

        TransitionTo(ToPetState(next));
    }

    private void ShowSpeechBubble(string text)
    {
        BubbleText.Text = text;
        SpeechBubble.Visibility = Visibility.Visible;
    }

    private void HideSpeechBubble()
    {
        SpeechBubble.Visibility = Visibility.Hidden;
    }

    // 以下為滑鼠事件。按下到判定點擊或拖曳之間，沿用 _isPressPending 暫停漫遊。

    private void PetImage_MouseLeftButtonDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        e.Handled = true;

        // 點擊與拖曳都從按下開始，算作互動。
        _inactivityClock.Restart();
        _pressStartPosition = e.GetPosition(this);
        _isPressPending = PetImage.CaptureMouse();

        // 走路時按下左鍵立即停步。進行中的 Interacting 則等判定結果。
        if (_state == PetState.Walking)
        {
            TransitionTo(PetState.Idle);
        }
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

        bool releasedInsideImage =
            new Rect(PetImage.RenderSize)
                .Contains(e.GetPosition(PetImage));

        EndPress();

        if (stayedWithinThreshold && releasedInsideImage)
        {
            TransitionTo(PetState.Interacting, ChooseClickReaction());
        }
        else
        {
            FinishPressWithoutClick();
        }
    }

    // 點擊要觸發哪種反應，規則在 ClickReactionPolicy。
    private InteractionKind ChooseClickReaction() =>
        _clickPolicy.Decide(
            isSleeping: _state == PetState.Sleeping,
            isAngry: _state == PetState.Interacting &&
                     _interaction == InteractionKind.Angry,
            nowMilliseconds: Environment.TickCount64) switch
        {
            ClickReaction.WakeUp => InteractionKind.WakeUp,
            ClickReaction.Angry => InteractionKind.Angry,
            _ => InteractionKind.Click
        };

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

    // 沒有構成點擊或拖曳：有進行中的反應就等它結束，睡著就繼續睡，
    // 否則回 Idle 並重新計時。
    private void FinishPressWithoutClick()
    {
        EndPress();

        if (_state != PetState.Interacting &&
            _state != PetState.Sleeping &&
            _state != PetState.Suspended)
        {
            TransitionTo(PetState.Idle);
        }
    }

    private void DragPet()
    {
        if (Mouse.LeftButton != MouseButtonState.Pressed)
        {
            FinishPressWithoutClick();
            return;
        }

        TransitionTo(PetState.Dragging);

        try
        {
            DragMove();
        }
        finally
        {
            EndPress();

            // 拖曳期間若已隱藏或最小化，保持 Suspended。
            if (_state == PetState.Dragging)
            {
                TransitionTo(PetState.Idle);
            }
        }
    }
}
