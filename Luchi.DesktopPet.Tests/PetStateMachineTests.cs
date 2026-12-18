namespace Luchi.DesktopPet.Tests;

public class PetStateMachineTests
{
    // 假的視窗與時鐘：記錄狀態進出，時間由測試控制。
    private sealed class Harness : IPetHost, IPetClock
    {
        public Harness()
        {
            Machine = new PetStateMachine(
                this,
                this,
                IdleLadder.Default,
                new ClickReactionPolicy(5, TimeSpan.FromSeconds(3)),
                new HourlyWavePolicy(Now));
        }

        public PetStateMachine Machine { get; }

        public List<string> Log { get; } = [];

        public bool IsWindowAvailable { get; set; } = true;

        // 久未互動前要不要先走去休息地點（TryStartRestWalk 的回傳值）。
        public bool RestWalkNeeded { get; set; }

        public int RestWalkRequests { get; private set; }

        // 拖曳放開後要不要掉落（TryStartFall 的回傳值）。
        public bool FallNeeded { get; set; }

        public int FallRequests { get; private set; }

        public bool TryStartFall()
        {
            FallRequests++;
            return FallNeeded;
        }

        public bool TryStartRestWalk()
        {
            RestWalkRequests++;
            return RestWalkNeeded;
        }

        public TimeSpan SinceLastInteraction { get; set; }

        public DateTime Now { get; set; } = new(2026, 12, 4, 9, 30, 0);

        public long TickCountMilliseconds { get; set; }

        public void MarkInteraction() => SinceLastInteraction = TimeSpan.Zero;

        public void ExitState(PetState state) => Log.Add($"exit {state}");

        public void EnterState(PetState state, InteractionKind interaction) =>
            Log.Add($"enter {state}");

        // 直接把狀態機帶到指定狀態，不留下紀錄。
        public void Go(
            PetState state,
            InteractionKind interaction = InteractionKind.Click)
        {
            Machine.TransitionTo(state, interaction);
            Log.Clear();
        }

        public void ClickAt(long ms)
        {
            TickCountMilliseconds = ms;
            Machine.PressStarted(captured: true);
            Machine.IsPressPending = false;
            Machine.Clicked();
        }
    }

    [Fact]
    public void RestCanFinishExactlyAtReadingDeadline()
    {
        var h = new Harness { SinceLastInteraction = TimeSpan.FromSeconds(54) };
        h.Go(PetState.Idle);
        h.Machine.IdleActionTick();
        Assert.Equal(TimeSpan.FromSeconds(6), h.Machine.TimeUntilReading);
        h.SinceLastInteraction += TimeSpan.FromSeconds(6);
        h.Machine.InteractionTimerElapsed();
        Assert.Equal(TimeSpan.Zero, h.Machine.SleepCountdownRemaining());
        h.Machine.SleepTimerElapsed();
        Assert.Equal(PetState.Reading, h.Machine.State);
    }

    [Fact]
    public void SleepPhasesFollowEntryClockAcrossTogglesAndRestartAfterInterruption()
    {
        var h = new Harness { TickCountMilliseconds = 12345 };
        h.Go(PetState.Sleeping);
        foreach (var (elapsed, phase, remaining) in new (int, SleepPhase, int?)[]
        {
            (0, SleepPhase.Standing, 8000), (7999, SleepPhase.Standing, 1),
            (8000, SleepPhase.Sitting, 22000), (29999, SleepPhase.Sitting, 1),
            (30000, SleepPhase.Lying, null)
        })
        {
            h.TickCountMilliseconds = 12345 + elapsed;
            Assert.Equal((SleepPhase.Standing, (TimeSpan?)null), h.Machine.SleepPresentation(false));
            var result = h.Machine.SleepPresentation(true);
            Assert.Equal(phase, result.Phase);
            Assert.Equal(remaining, result.Remaining?.TotalMilliseconds);
        }
        h.Machine.DragStarted();
        h.Go(PetState.Sleeping);
        Assert.Equal((SleepPhase.Standing, TimeSpan.FromSeconds(8)), h.Machine.SleepPresentation(true));
    }

    private static PetState State(Harness h) => h.Machine.State;

    [Fact]
    public void NaturalTouchCountsSuppressedClicksAndDoesNotExtendAnger()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.SetNaturalTouch(true);
        h.ClickAt(0);
        h.Log.Clear();
        h.ClickAt(100);
        h.ClickAt(200);
        Assert.Empty(h.Log);
        h.ClickAt(5000);
        Assert.Equal(InteractionKind.Angry, h.Machine.Interaction);
        h.Log.Clear();
        h.ClickAt(5100);
        Assert.Empty(h.Log);
        h.ClickAt(7000);
        h.ClickAt(7100);
        h.Machine.InteractionTimerElapsed();
        h.ClickAt(8100);
        Assert.Equal(InteractionKind.Angry, h.Machine.Interaction);
    }

    [Fact]
    public void NaturalTouchConsumesOnlyTheClicksThatTriggeredAnger()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.SetNaturalTouch(true);
        h.ClickAt(0);
        h.ClickAt(100);
        h.ClickAt(200);
        h.ClickAt(300);
        Assert.Equal(InteractionKind.Angry, h.Machine.Interaction);

        // 三秒反應結束時，原來四下仍全部落在五秒窗口內。
        h.TickCountMilliseconds = 3300;
        h.Machine.InteractionTimerElapsed();
        h.ClickAt(3301);
        Assert.Equal(InteractionKind.Click, h.Machine.Interaction);
        h.Log.Clear();
        h.ClickAt(3400);
        h.ClickAt(3500);
        Assert.Empty(h.Log);
        h.ClickAt(3600);
        Assert.Equal(InteractionKind.Angry, h.Machine.Interaction);
    }

    [Fact]
    public void AbsenceSpansSleepAndRestoreWithoutWakingPet()
    {
        var h = new Harness();
        h.Go(PetState.Sleeping);
        h.TickCountMilliseconds = PetAbsencePolicy.DelayMs;
        Assert.True(h.Machine.Absence.TryRemind(h.TickCountMilliseconds));
        Assert.Equal(PetState.Sleeping, State(h));
        h.Go(PetState.Suspended);
        h.Machine.SyncWindowAvailability();
        Assert.Null(h.Machine.Absence.Remaining(h.TickCountMilliseconds));
        h.Machine.DragStarted();
        Assert.True(h.Machine.ReturningInteraction);
        Assert.Equal(PetAbsencePolicy.DelayMs, h.Machine.Absence.Remaining(h.TickCountMilliseconds));
    }

    // ---- 狀態切換與視窗可用性 ----

    [Fact]
    public void StartsSuspended()
    {
        Assert.Equal(PetState.Suspended, State(new Harness()));
    }

    [Fact]
    public void TransitionTo_ExitsOldStateThenEntersNewState()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        h.Machine.TransitionTo(PetState.Reading);

        Assert.Equal(["exit Idle", "enter Reading"], h.Log);
        Assert.Equal(PetState.Reading, State(h));
    }

    [Fact]
    public void TransitionTo_WhenWindowUnavailable_BecomesSuspended()
    {
        var h = new Harness { IsWindowAvailable = false };

        h.Machine.TransitionTo(PetState.Walking);

        Assert.Equal(PetState.Suspended, State(h));
        Assert.Equal(["exit Suspended", "enter Suspended"], h.Log);
    }

    [Fact]
    public void FirstTimeAvailable_GoesIdleWithoutWaving()
    {
        var h = new Harness();

        h.Machine.SyncWindowAvailability();

        Assert.Equal(PetState.Idle, State(h));
        Assert.False(h.Machine.HasGreeted);
    }

    [Fact]
    public void ContentRendered_GreetsWithWaveOnce()
    {
        var h = new Harness();

        h.Machine.ContentRendered();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Wave, h.Machine.Interaction);
        Assert.True(h.Machine.HasGreeted);
    }

    [Fact]
    public void Restore_AfterGreeting_WavesAndRestartsInactivity()
    {
        var h = new Harness();
        h.Machine.ContentRendered();
        h.IsWindowAvailable = false;
        h.Machine.SyncWindowAvailability();
        Assert.Equal(PetState.Suspended, State(h));

        h.SinceLastInteraction = TimeSpan.FromMinutes(4);
        h.IsWindowAvailable = true;
        h.Machine.SyncWindowAvailability();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Wave, h.Machine.Interaction);
        Assert.Equal(TimeSpan.Zero, h.SinceLastInteraction);
    }

    [Theory]
    [InlineData((int)PetState.Idle)]
    [InlineData((int)PetState.Walking)]
    [InlineData((int)PetState.Reading)]
    [InlineData((int)PetState.Sad)]
    [InlineData((int)PetState.Sleeping)]
    [InlineData((int)PetState.Interacting)]
    public void WindowHidden_SuspendsFromAnyState(int state)
    {
        var h = new Harness();
        h.Go((PetState)state);

        h.IsWindowAvailable = false;
        h.Machine.SyncWindowAvailability();

        Assert.Equal(PetState.Suspended, State(h));
    }

    // ---- 滑鼠 ----

    [Fact]
    public void Press_WhileWalking_StopsWalking()
    {
        var h = new Harness();
        h.Go(PetState.Walking);

        h.Machine.PressStarted(captured: true);

        Assert.Equal(PetState.Idle, State(h));
        Assert.True(h.Machine.IsPressPending);
    }

    [Fact]
    public void Press_MarksInteraction()
    {
        var h = new Harness();
        h.Go(PetState.Reading);
        h.SinceLastInteraction = TimeSpan.FromMinutes(2);

        h.Machine.PressStarted(captured: true);

        Assert.Equal(TimeSpan.Zero, h.SinceLastInteraction);
    }

    [Fact]
    public void Press_WithoutCapture_IsNotPending()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        h.Machine.PressStarted(captured: false);

        Assert.False(h.Machine.IsPressPending);
    }

    [Fact]
    public void Press_WhileInteracting_KeepsInteracting()
    {
        var h = new Harness();
        h.Go(PetState.Interacting, InteractionKind.Click);

        h.Machine.PressStarted(captured: true);

        Assert.Equal(PetState.Interacting, State(h));
    }

    [Fact]
    public void Click_FromIdle_ReactsWithClick()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        h.ClickAt(0);

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Click, h.Machine.Interaction);
    }

    [Fact]
    public void Click_WhileSleeping_WakesUp()
    {
        var h = new Harness();
        h.Go(PetState.Sleeping);

        h.ClickAt(0);

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.WakeUp, h.Machine.Interaction);
    }

    [Fact]
    public void RapidClicks_FifthBecomesAngry_AndStaysAngry()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        for (int i = 0; i < 4; i++)
        {
            h.ClickAt(i * 200);
            Assert.Equal(InteractionKind.Click, h.Machine.Interaction);
        }

        h.ClickAt(800);
        Assert.Equal(InteractionKind.Angry, h.Machine.Interaction);

        h.ClickAt(1000);
        Assert.Equal(InteractionKind.Angry, h.Machine.Interaction);
        Assert.Equal(PetState.Interacting, State(h));
    }

    [Fact]
    public void WakeUpClick_DoesNotCountTowardsAnger()
    {
        var h = new Harness();
        h.Go(PetState.Sleeping);
        h.ClickAt(0);
        Assert.Equal(InteractionKind.WakeUp, h.Machine.Interaction);

        for (int i = 1; i <= 4; i++)
        {
            h.ClickAt(i * 200);
            Assert.Equal(InteractionKind.Click, h.Machine.Interaction);
        }
    }

    [Fact]
    public void InteractionTimer_ReturnsToIdle()
    {
        var h = new Harness();
        h.Go(PetState.Interacting, InteractionKind.Click);

        Assert.True(h.Machine.InteractionTimerElapsed());
        Assert.Equal(PetState.Idle, State(h));
    }

    [Theory]
    [InlineData((int)PetState.Idle)]
    [InlineData((int)PetState.Walking)]
    [InlineData((int)PetState.Sleeping)]
    [InlineData((int)PetState.Suspended)]
    public void InteractionTimer_OutsideInteracting_DoesNothing(int state)
    {
        var h = new Harness();
        h.Go((PetState)state);

        Assert.False(h.Machine.InteractionTimerElapsed());
        Assert.Equal((PetState)state, State(h));
        Assert.Empty(h.Log);
    }

    [Theory]
    [InlineData((int)PetState.Idle, (int)PetState.Idle)]
    [InlineData((int)PetState.Dragging, (int)PetState.Idle)]
    [InlineData((int)PetState.Reading, (int)PetState.Idle)]
    [InlineData((int)PetState.Sad, (int)PetState.Idle)]
    [InlineData((int)PetState.Walking, (int)PetState.Idle)]
    [InlineData((int)PetState.Interacting, (int)PetState.Interacting)]
    [InlineData((int)PetState.Sleeping, (int)PetState.Sleeping)]
    [InlineData((int)PetState.Suspended, (int)PetState.Suspended)]
    public void PressEndedWithoutClick_OnlyInterruptsStatesThatShould(
        int from,
        int expected)
    {
        var h = new Harness();
        h.IsWindowAvailable = (PetState)from != PetState.Suspended;
        h.Go((PetState)from);

        h.Machine.PressEndedWithoutClick();

        Assert.Equal((PetState)expected, State(h));
    }

    [Fact]
    public void Drag_StartsDraggingAndEndsIdle()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        h.Machine.DragStarted();
        Assert.Equal(PetState.Dragging, State(h));

        h.Machine.DragEnded();
        Assert.Equal(PetState.Idle, State(h));
    }

    [Fact]
    public void Drag_WindowHiddenDuringDrag_StaysSuspended()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.DragStarted();

        h.IsWindowAvailable = false;
        h.Machine.SyncWindowAvailability();
        h.Machine.DragEnded();

        Assert.Equal(PetState.Suspended, State(h));
    }

    [Fact]
    public void Drag_HiddenAndRestoredDuringDrag_DoesNotInterruptTheWave()
    {
        var h = new Harness();
        h.Machine.ContentRendered();
        h.Machine.InteractionTimerElapsed();
        h.Machine.DragStarted();

        h.IsWindowAvailable = false;
        h.Machine.SyncWindowAvailability();
        h.IsWindowAvailable = true;
        h.Machine.SyncWindowAvailability();
        Assert.Equal(PetState.Interacting, State(h));

        h.Machine.DragEnded();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Wave, h.Machine.Interaction);
    }

    [Fact]
    public void Drag_WhileSleeping_WakesToIdle()
    {
        var h = new Harness();
        h.Go(PetState.Sleeping);

        h.Machine.PressStarted(captured: true);
        h.Machine.IsPressPending = false;
        h.Machine.DragStarted();
        h.Machine.DragEnded();

        Assert.Equal(PetState.Idle, State(h));
        Assert.Equal(TimeSpan.Zero, h.SinceLastInteraction);
    }

    // ---- 待機階梯 ----

    [Theory]
    [InlineData((int)PetState.Idle, 1, (int)PetState.Reading)]
    [InlineData((int)PetState.Reading, 3, (int)PetState.Sad)]
    [InlineData((int)PetState.Sad, 5, (int)PetState.Sleeping)]
    public void SleepTimer_AdvancesWhenThresholdReached(
        int from,
        int minutes,
        int expected)
    {
        var h = new Harness();
        h.Go((PetState)from);
        h.SinceLastInteraction = TimeSpan.FromMinutes(minutes);

        Assert.Equal(SleepTickResult.Advanced, h.Machine.SleepTimerElapsed());
        Assert.Equal((PetState)expected, State(h));
    }

    // ---- 拖放後掉落 ----

    [Fact]
    public void DragEnded_InMidAir_StartsFalling()
    {
        var h = new Harness { FallNeeded = true };
        h.Go(PetState.Dragging);

        h.Machine.DragEnded();

        Assert.Equal(PetState.Falling, State(h));
        Assert.Equal(["exit Dragging", "enter Falling"], h.Log);
    }

    [Fact]
    public void DragEnded_OnTheGround_GoesStraightToIdle()
    {
        var h = new Harness { FallNeeded = false };
        h.Go(PetState.Dragging);

        h.Machine.DragEnded();

        Assert.Equal(PetState.Idle, State(h));
        Assert.Equal(1, h.FallRequests);
    }

    [Fact]
    public void DragEnded_WindowHiddenMeanwhile_StaysSuspendedAndNeverAsksToFall()
    {
        var h = new Harness { FallNeeded = true };
        h.Go(PetState.Dragging);
        h.IsWindowAvailable = false;

        h.Machine.DragEnded();

        Assert.Equal(PetState.Suspended, State(h));
        Assert.Equal(0, h.FallRequests);
    }

    [Fact]
    public void DragEnded_WhenNotDragging_DoesNotAskToFall()
    {
        var h = new Harness { FallNeeded = true };
        h.Go(PetState.Idle);

        h.Machine.DragEnded();

        Assert.Equal(0, h.FallRequests);
        Assert.Equal(PetState.Idle, State(h));
    }

    [Fact]
    public void FallLanded_PlaysLandingThenReturnsToIdle()
    {
        var h = new Harness();
        h.Go(PetState.Falling);

        h.Machine.FallLanded();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Landing, h.Machine.Interaction);
        Assert.Equal(["exit Falling", "enter Interacting"], h.Log);
        Assert.True(h.Machine.InteractionTimerElapsed());
        Assert.Equal(PetState.Idle, State(h));
    }

    [Theory]
    [InlineData((int)PetState.Idle)]
    [InlineData((int)PetState.Walking)]
    [InlineData((int)PetState.Dragging)]
    [InlineData((int)PetState.Sleeping)]
    [InlineData((int)PetState.Suspended)]
    public void FallLanded_WhenNotFalling_IsIgnored(int state)
    {
        var h = new Harness();
        h.Go((PetState)state);

        h.Machine.FallLanded();

        Assert.Equal((PetState)state, State(h));
        Assert.Empty(h.Log);
    }

    [Fact]
    public void PressWhileFalling_CatchesHerAndMarksInteraction()
    {
        var h = new Harness();
        h.Go(PetState.Falling);
        h.SinceLastInteraction = TimeSpan.FromSeconds(40);

        h.Machine.PressStarted(captured: true);

        Assert.Equal(PetState.Idle, State(h));
        Assert.Equal(TimeSpan.Zero, h.SinceLastInteraction);
    }

    [Fact]
    public void Falling_CaughtThenDraggedAgain_FallsAgainOnRelease()
    {
        var h = new Harness { FallNeeded = true };
        h.Go(PetState.Falling);
        h.Machine.PressStarted(captured: true);
        h.Machine.IsPressPending = false;
        h.Machine.DragStarted();

        h.Machine.DragEnded();

        Assert.Equal(PetState.Falling, State(h));
    }

    [Fact]
    public void Falling_IgnoresSleepChatterAndHourlyWave()
    {
        var h = new Harness { Now = new DateTime(2026, 12, 4, 10, 1, 0) };
        h.Go(PetState.Falling);
        h.SinceLastInteraction = TimeSpan.FromMinutes(10);

        Assert.Equal(SleepTickResult.Ignored, h.Machine.SleepTimerElapsed());
        h.Machine.ChatterTick();
        h.Machine.HourlyWaveTick();

        Assert.Equal(PetState.Falling, State(h));
        Assert.Empty(h.Log);
    }

    [Fact]
    public void Falling_WindowHidden_Suspends()
    {
        var h = new Harness();
        h.Go(PetState.Falling);
        h.IsWindowAvailable = false;

        h.Machine.SyncWindowAvailability();

        Assert.Equal(PetState.Suspended, State(h));
        Assert.Equal(["exit Falling", "enter Suspended"], h.Log);
    }

    [Fact]
    public void Falling_InteractionTimerElapsedDoesNothing()
    {
        var h = new Harness();
        h.Go(PetState.Falling);

        Assert.False(h.Machine.InteractionTimerElapsed());
        Assert.Equal(PetState.Falling, State(h));
    }

    // ---- 餵食 ----

    [Fact]
    public void Feeding_ExpiresToIdle()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.Fed();
        Assert.True(h.Machine.InteractionTimerElapsed());
        Assert.Equal(PetState.Idle, State(h));
    }

    [Fact]
    public void Feeding_ClickReplacesInteraction()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.Fed();
        h.Log.Clear();
        h.ClickAt(100);
        Assert.Equal(["exit Interacting", "enter Interacting"], h.Log);
        Assert.Equal(InteractionKind.Click, h.Machine.Interaction);
    }

    [Fact]
    public void Feeding_DragIgnoresTimeoutAndLands()
    {
        var h = new Harness { FallNeeded = true };
        h.Go(PetState.Idle);
        h.Machine.Fed();
        h.Machine.DragStarted();
        Assert.False(h.Machine.InteractionTimerElapsed());
        Assert.Equal(PetState.Dragging, State(h));
        h.Machine.DragEnded();
        Assert.Equal(PetState.Falling, State(h));
        h.Machine.FallLanded();
        Assert.Equal(InteractionKind.Landing, h.Machine.Interaction);
        Assert.True(h.Machine.InteractionTimerElapsed());
        Assert.Equal(PetState.Idle, State(h));
    }

    [Theory]
    [InlineData((int)PetState.Idle)]
    [InlineData((int)PetState.Walking)]
    [InlineData((int)PetState.Reading)]
    [InlineData((int)PetState.Sleeping)]
    public void Fed_ShowsFeedingAndCountsAsInteraction(int state)
    {
        var h = new Harness();
        h.Go((PetState)state);
        h.SinceLastInteraction = TimeSpan.FromMinutes(6);

        h.Machine.Fed();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Feeding, h.Machine.Interaction);
        Assert.Equal(TimeSpan.Zero, h.SinceLastInteraction);
    }

    [Theory]
    [InlineData((int)PetState.Dragging)]
    [InlineData((int)PetState.Falling)]
    [InlineData((int)PetState.Suspended)]
    public void Fed_WhenNotPossible_IsIgnored(int state)
    {
        var h = new Harness();
        h.Go((PetState)state);

        h.Machine.Fed();

        Assert.Equal((PetState)state, State(h));
        Assert.Empty(h.Log);
    }

    // ---- 邊緣反應 ----

    [Fact]
    public void EdgeReached_WhileWalking_PeeksThenReturnsToIdle()
    {
        var h = new Harness();
        h.Go(PetState.Walking);

        h.Machine.EdgeReached();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.EdgePeek, h.Machine.Interaction);
        Assert.True(h.Machine.InteractionTimerElapsed());
        Assert.Equal(PetState.Idle, State(h));
    }

    [Theory]
    [InlineData((int)PetState.Idle)]
    [InlineData((int)PetState.Dragging)]
    [InlineData((int)PetState.Reading)]
    public void EdgeReached_OutsideWalking_IsIgnored(int state)
    {
        var h = new Harness();
        h.Go((PetState)state);

        h.Machine.EdgeReached();

        Assert.Equal((PetState)state, State(h));
    }

    // ---- 待機小動作 ----

    [Fact]
    public void IdleActionTick_WhenIdle_StartsAnAction()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        h.Machine.IdleActionTick();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.IdleAction, h.Machine.Interaction);
        Assert.Equal(["exit Idle", "enter Interacting"], h.Log);
    }

    [Fact]
    public void IdleActionTick_DoesNotCountAsUserInteraction()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromSeconds(45);

        h.Machine.IdleActionTick();

        Assert.Equal(TimeSpan.FromSeconds(45), h.SinceLastInteraction);
    }

    [Fact]
    public void IdleAction_EndsBackInIdle()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.IdleActionTick();

        Assert.True(h.Machine.InteractionTimerElapsed());
        Assert.Equal(PetState.Idle, State(h));
    }

    [Fact]
    public void IdleAction_ClickDuringAction_ReplacesItWithTheClickReaction()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.IdleActionTick();

        h.Machine.Clicked(TouchZone.Body);

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Click, h.Machine.Interaction);
    }

    [Fact]
    public void IdleAction_DoesNotMarkTheHourlyWaveAsHandled()
    {
        var h = new Harness { Now = new DateTime(2026, 12, 4, 10, 1, 0) };
        h.Go(PetState.Idle);
        h.Machine.IdleActionTick();
        h.Machine.InteractionTimerElapsed();

        h.Machine.HourlyWaveTick();

        Assert.Equal(InteractionKind.Wave, h.Machine.Interaction);
    }

    [Theory]
    [InlineData((int)PetState.Walking)]
    [InlineData((int)PetState.Interacting)]
    [InlineData((int)PetState.Dragging)]
    [InlineData((int)PetState.Falling)]
    [InlineData((int)PetState.Reading)]
    [InlineData((int)PetState.Sad)]
    [InlineData((int)PetState.Sleeping)]
    [InlineData((int)PetState.Suspended)]
    public void IdleActionTick_OutsideIdle_Skips(int state)
    {
        var h = new Harness();
        h.Go((PetState)state);

        h.Machine.IdleActionTick();

        Assert.Equal((PetState)state, State(h));
        Assert.Empty(h.Log);
    }

    [Fact]
    public void IdleActionTick_WhilePressPending_Skips()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.IsPressPending = true;

        h.Machine.IdleActionTick();

        Assert.Equal(PetState.Idle, State(h));
    }

    // ---- 觸摸位置與自言自語 ----

    [Fact]
    public void Clicked_OnHead_BecomesHeadPat()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        h.Machine.Clicked(TouchZone.Head);

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.HeadPat, h.Machine.Interaction);
    }

    [Fact]
    public void Clicked_OnBody_StaysAPlainClick()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        h.Machine.Clicked(TouchZone.Body);

        Assert.Equal(InteractionKind.Click, h.Machine.Interaction);
    }

    [Fact]
    public void Clicked_WithoutZone_DefaultsToBody()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        h.Machine.Clicked();

        Assert.Equal(InteractionKind.Click, h.Machine.Interaction);
    }

    [Fact]
    public void Clicked_OnHeadWhileSleeping_WakesUpInsteadOfHeadPat()
    {
        var h = new Harness();
        h.Go(PetState.Sleeping);

        h.Machine.Clicked(TouchZone.Head);

        Assert.Equal(InteractionKind.WakeUp, h.Machine.Interaction);
    }

    [Fact]
    public void Clicked_OnHeadRepeatedly_StillTurnsAngry()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        for (int i = 0; i < 5; i++)
        {
            h.TickCountMilliseconds = i * 200;
            h.Machine.Clicked(TouchZone.Head);
        }

        Assert.Equal(InteractionKind.Angry, h.Machine.Interaction);
    }

    [Fact]
    public void HeadPat_EndsBackInIdleLikeAnyReaction()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.Clicked(TouchZone.Head);

        Assert.True(h.Machine.InteractionTimerElapsed());
        Assert.Equal(PetState.Idle, State(h));
    }

    [Fact]
    public void ChatterTick_WhenIdle_Speaks()
    {
        var h = new Harness();
        h.Go(PetState.Idle);

        h.Machine.ChatterTick();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Chat, h.Machine.Interaction);
    }

    [Fact]
    public void ChatterTick_DoesNotCountAsUserInteraction()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromSeconds(50);

        h.Machine.ChatterTick();

        Assert.Equal(TimeSpan.FromSeconds(50), h.SinceLastInteraction);
    }

    [Fact]
    public void ChatterTick_DoesNotMarkTheHourlyWaveAsHandled()
    {
        var h = new Harness { Now = new DateTime(2026, 12, 4, 10, 1, 0) };
        h.Go(PetState.Idle);
        h.Machine.ChatterTick();
        h.Machine.InteractionTimerElapsed();

        h.Machine.HourlyWaveTick();

        Assert.Equal(InteractionKind.Wave, h.Machine.Interaction);
    }

    [Theory]
    [InlineData((int)PetState.Walking)]
    [InlineData((int)PetState.Interacting)]
    [InlineData((int)PetState.Dragging)]
    [InlineData((int)PetState.Falling)]
    [InlineData((int)PetState.Reading)]
    [InlineData((int)PetState.Sad)]
    [InlineData((int)PetState.Sleeping)]
    [InlineData((int)PetState.Suspended)]
    public void ChatterTick_OutsideIdle_Skips(int state)
    {
        var h = new Harness();
        h.Go((PetState)state);

        h.Machine.ChatterTick();

        Assert.Equal((PetState)state, State(h));
        Assert.Empty(h.Log);
    }

    [Fact]
    public void ChatterTick_WhilePressPending_Skips()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.IsPressPending = true;

        h.Machine.ChatterTick();

        Assert.Equal(PetState.Idle, State(h));
    }

    // ---- 先走到休息地點再看書 ----

    [Fact]
    public void SleepTimer_FirstStageNeedingARestWalk_StartsWalkingInsteadOfReading()
    {
        var h = new Harness { RestWalkNeeded = true };
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromMinutes(1);

        Assert.Equal(SleepTickResult.Advanced, h.Machine.SleepTimerElapsed());

        Assert.Equal(PetState.Walking, State(h));
        Assert.Equal(["exit Idle", "enter Walking"], h.Log);
    }

    [Fact]
    public void RestWalk_ArrivingBackInIdle_ThenReadsOnceAtTheRestSpot()
    {
        var h = new Harness { RestWalkNeeded = true };
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromMinutes(1);
        h.Machine.SleepTimerElapsed();

        // 走到了：視窗端回到 Idle，之後睡意階梯立刻再次到期。已在休息地點，不用再走。
        h.RestWalkNeeded = false;
        h.Machine.TransitionTo(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromMinutes(1.1);

        Assert.Equal(SleepTickResult.Advanced, h.Machine.SleepTimerElapsed());
        Assert.Equal(PetState.Reading, State(h));
    }

    [Fact]
    public void RestWalk_InterruptedByPress_StopsWalkingAndStartsOver()
    {
        var h = new Harness { RestWalkNeeded = true };
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromMinutes(1);
        h.Machine.SleepTimerElapsed();

        h.Machine.PressStarted(captured: true);

        Assert.Equal(PetState.Idle, State(h));
        Assert.Equal(TimeSpan.Zero, h.SinceLastInteraction);
    }

    [Theory]
    [InlineData((int)PetState.Reading, 3)]
    [InlineData((int)PetState.Sad, 5)]
    public void SleepTimer_LaterStages_NeverStartARestWalk(int from, int minutes)
    {
        var h = new Harness { RestWalkNeeded = true };
        h.Go((PetState)from);
        h.SinceLastInteraction = TimeSpan.FromMinutes(minutes);

        h.Machine.SleepTimerElapsed();

        Assert.Equal(0, h.RestWalkRequests);
        Assert.NotEqual(PetState.Walking, State(h));
    }

    [Fact]
    public void SleepTimer_RecountAndIgnored_NeverAskForARestWalk()
    {
        var h = new Harness { RestWalkNeeded = true };
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromSeconds(30);
        h.Machine.SleepTimerElapsed();

        h.Go(PetState.Sleeping);
        h.SinceLastInteraction = TimeSpan.FromMinutes(10);
        h.Machine.SleepTimerElapsed();

        Assert.Equal(0, h.RestWalkRequests);
    }

    [Fact]
    public void SleepTimer_NoRestWalkNeeded_ReadsInPlace()
    {
        var h = new Harness { RestWalkNeeded = false };
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromMinutes(1);

        h.Machine.SleepTimerElapsed();

        Assert.Equal(1, h.RestWalkRequests);
        Assert.Equal(PetState.Reading, State(h));
    }

    [Fact]
    public void SleepTimer_BeforeThreshold_AsksToRecount()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromSeconds(59);

        Assert.Equal(SleepTickResult.Recount, h.Machine.SleepTimerElapsed());
        Assert.Equal(PetState.Idle, State(h));
    }

    [Fact]
    public void SleepTimer_WhilePressPending_AsksToRecount()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromMinutes(2);
        h.Machine.IsPressPending = true;

        Assert.Equal(SleepTickResult.Recount, h.Machine.SleepTimerElapsed());
        Assert.Equal(PetState.Idle, State(h));
    }

    [Theory]
    [InlineData((int)PetState.Sleeping)]
    [InlineData((int)PetState.Walking)]
    [InlineData((int)PetState.Interacting)]
    [InlineData((int)PetState.Dragging)]
    [InlineData((int)PetState.Suspended)]
    public void SleepTimer_OutsideLadder_IsIgnored(int state)
    {
        var h = new Harness();
        h.Go((PetState)state);
        h.SinceLastInteraction = TimeSpan.FromMinutes(10);

        Assert.Equal(SleepTickResult.Ignored, h.Machine.SleepTimerElapsed());
        Assert.Equal((PetState)state, State(h));
    }

    [Fact]
    public void SleepCountdown_IsMeasuredFromLastInteraction()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromSeconds(20);

        Assert.Equal(TimeSpan.FromSeconds(40), h.Machine.SleepCountdownRemaining());
    }

    [Fact]
    public void SleepCountdown_IsZeroOutsideLadder()
    {
        var h = new Harness();
        h.Go(PetState.Walking);

        Assert.Equal(TimeSpan.Zero, h.Machine.SleepCountdownRemaining());
    }

    [Fact]
    public void Roaming_DoesNotResetTheLadder()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.SinceLastInteraction = TimeSpan.FromSeconds(30);

        h.Machine.TransitionTo(PetState.Walking);
        h.SinceLastInteraction += TimeSpan.FromSeconds(10);
        h.Machine.TransitionTo(PetState.Idle);

        Assert.Equal(TimeSpan.FromSeconds(20), h.Machine.SleepCountdownRemaining());
    }

    // ---- 整點揮手 ----

    [Fact]
    public void HourlyWave_AtTopOfHour_WhenIdle_Waves()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Now = new DateTime(2026, 12, 4, 10, 0, 5);

        h.Machine.HourlyWaveTick();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Wave, h.Machine.Interaction);
    }

    [Theory]
    [InlineData((int)PetState.Walking)]
    [InlineData((int)PetState.Reading)]
    [InlineData((int)PetState.Sad)]
    [InlineData((int)PetState.Sleeping)]
    [InlineData((int)PetState.Interacting)]
    public void HourlyWave_WhenNotIdle_DoesNotWave(int state)
    {
        var h = new Harness();
        h.Go((PetState)state, InteractionKind.Click);
        h.Now = new DateTime(2026, 12, 4, 10, 0, 5);

        h.Machine.HourlyWaveTick();

        Assert.Equal((PetState)state, State(h));
        Assert.Empty(h.Log);
    }

    [Fact]
    public void HourlyWave_WhilePressPending_DoesNotWave()
    {
        var h = new Harness();
        h.Go(PetState.Idle);
        h.Machine.IsPressPending = true;
        h.Now = new DateTime(2026, 12, 4, 10, 0, 5);

        h.Machine.HourlyWaveTick();

        Assert.Equal(PetState.Idle, State(h));
    }

    [Fact]
    public void HourlyWave_BusyAtTopOfHour_WavesWhenIdleWithinGrace()
    {
        var h = new Harness();
        h.Go(PetState.Walking);
        h.Now = new DateTime(2026, 12, 4, 10, 0, 5);
        h.Machine.HourlyWaveTick();
        Assert.Equal(PetState.Walking, State(h));

        h.Machine.TransitionTo(PetState.Idle);
        h.Now = new DateTime(2026, 12, 4, 10, 2, 0);
        h.Machine.HourlyWaveTick();

        Assert.Equal(PetState.Interacting, State(h));
        Assert.Equal(InteractionKind.Wave, h.Machine.Interaction);
    }

    [Fact]
    public void AnyWave_MarksTheHourHandled()
    {
        var h = new Harness();
        h.Now = new DateTime(2026, 12, 4, 10, 1, 0);
        h.Machine.ContentRendered();
        h.Machine.InteractionTimerElapsed();
        Assert.Equal(PetState.Idle, State(h));

        h.Now = new DateTime(2026, 12, 4, 10, 2, 0);
        h.Machine.HourlyWaveTick();

        Assert.Equal(PetState.Idle, State(h));
    }

    [Fact]
    public void ResolvedToSuspended_DoesNotMarkTheHourHandled()
    {
        var h = new Harness { IsWindowAvailable = false };
        h.Now = new DateTime(2026, 12, 4, 10, 1, 0);

        h.Machine.TransitionTo(PetState.Interacting, InteractionKind.Wave);
        Assert.Equal(PetState.Suspended, State(h));

        h.IsWindowAvailable = true;
        h.Machine.TransitionTo(PetState.Idle);
        h.Machine.HourlyWaveTick();

        Assert.Equal(PetState.Interacting, State(h));
    }
}
