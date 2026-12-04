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
        // 由滑鼠控制視窗位置。
        Dragging,
        // 視窗隱藏或最小化；所有計時器停止。
        Suspended
    }

    private enum InteractionKind
    {
        Click,
        Wave
    }

    private static readonly TimeSpan ClickReactionDuration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan WaveDuration = TimeSpan.FromSeconds(2.5);

    private readonly DispatcherTimer _interactionTimer = new();
    private PetState _state = PetState.Suspended;

    private void InitializePetState()
    {
        _interactionTimer.Tick += InteractionTimer_Tick;

        Loaded += (_, _) => SyncWindowAvailability();
        IsVisibleChanged += (_, _) => SyncWindowAvailability();
        StateChanged += (_, _) => SyncWindowAvailability();

        // 第一次顯示後打招呼；之後從隱藏或最小化還原只回到 Idle。
        ContentRendered += (_, _) =>
        {
            SyncWindowAvailability();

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
            TransitionTo(PetState.Idle);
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
                break;

            case PetState.Walking:
                EnterWalking();
                break;

            case PetState.Interacting:
                EnterInteracting(interaction);
                break;

            case PetState.Dragging:
                PetImage.Source = _idleSprite;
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
                _interactionTimer.Interval = WaveDuration;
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
            TransitionTo(PetState.Interacting, InteractionKind.Click);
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

    // 沒有構成點擊或拖曳：有進行中的反應就等它結束，否則回 Idle 並重新計時。
    private void FinishPressWithoutClick()
    {
        EndPress();

        if (_state != PetState.Interacting && _state != PetState.Suspended)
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
