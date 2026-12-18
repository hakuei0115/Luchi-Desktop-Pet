namespace Luchi.DesktopPet;

internal enum PetState
{
    // 睜眼待機。計時眨眼與漫遊。
    Idle,
    // 沿路線走路，播放對應方向的影格。
    Walking,
    // 播放互動反應（Happy 與氣泡、揮手），到期後回到 Idle。
    Interacting,
    // 由滑鼠控制視窗位置，顯示 Surprised。
    Dragging,
    // 放開後在半空中，受重力掉到地面；保持 Surprised，落地後回到 Idle。
    Falling,
    // 久未互動的第一階段：自己看書。停止眨眼與漫遊。
    Reading,
    // 久未互動的第二階段：難過並顯示氣泡吸引注意。停止眨眼與漫遊。
    Sad,
    // 久未互動後打瞌睡，只顯示 Sleepy 圖；停止眨眼與漫遊，點擊或拖曳叫醒。
    Sleeping,
    // 視窗隱藏或最小化；所有計時器停止。
    Suspended
}

internal enum InteractionKind
{
    Click,
    Seeking,
    ReturnGreeting,
    Wave,
    // 被點擊叫醒，顯示睡眼惺忪（Drowsy）。
    WakeUp,
    // 點到頭（圖片上方）：享受地閉上眼睛。
    HeadPat,
    // 待機時自己說一句話。
    Chat,
    // 待機時自己做一個小動作（打哈欠、伸懶腰、東張西望），播完回到 Idle。
    IdleAction,
    // 短時間內連續點擊太多次。
    Angry,
    // 漫遊走到螢幕左右邊緣：停下來往外張望一下。
    EdgePeek,
    // 掉到地面的瞬間：身體壓扁再彈回，播完回到 Idle。
    Landing,
    // 被餵食（或太飽吃不下）。
    Feeding
}

internal enum SleepTickResult
{
    // 目前狀態不在階梯上，或已經是最後一階。
    Ignored,
    // 還沒到時間（剛互動過或正在按著滑鼠），呼叫端要重新倒數。
    Recount,
    // 已進入下一階。
    Advanced
}

// 時間來源。正式版用系統時鐘，測試時換成可控制的假時鐘。
internal interface IPetClock
{
    // 距離上次互動（滑鼠按下）的時間。漫遊與滑鼠移動不算互動。
    TimeSpan SinceLastInteraction { get; }

    void MarkInteraction();

    DateTime Now { get; }

    long TickCountMilliseconds { get; }
}

// 狀態機的執行端（視窗）：負責畫面、計時器等實際動作。
internal interface IPetHost
{
    // 視窗已載入、可見且不是最小化。
    bool IsWindowAvailable { get; }

    void ExitState(PetState state);

    void EnterState(PetState state, InteractionKind interaction);

    // 拖曳放開後呼叫：若露希離地面還有一段距離，就準備好掉落並回傳 true，
    // 由狀態機切到 Falling；否則回傳 false。視窗不可用時也回傳 false。
    bool TryStartFall();

    // 久未互動要開始休息（看書）前呼叫：若露希離休息地點（螢幕底部角落）還有一段距離，
    // 就準備好走過去的路線並回傳 true，由狀態機切到 Walking；否則回傳 false，就地休息。
    // 漫遊關閉或視窗不可用時也回傳 false。
    bool TryStartRestWalk();
}

// 有限狀態機的規則：什麼事件在什麼狀態下會轉到哪個狀態。
// 所有狀態切換都經過 TransitionTo，並依序呼叫 host 的 ExitState、EnterState。
// 不依賴 WPF，時間由 IPetClock 提供，方便測試。
internal sealed class PetStateMachine
{
    private readonly IPetHost _host;
    private readonly IPetClock _clock;
    private readonly IdleLadder _idleLadder;
    private readonly ClickReactionPolicy _clickPolicy;
    private readonly HourlyWavePolicy _hourlyWave;

    public PetStateMachine(
        IPetHost host,
        IPetClock clock,
        IdleLadder idleLadder,
        ClickReactionPolicy clickPolicy,
        HourlyWavePolicy hourlyWave)
    {
        Absence = new PetAbsencePolicy(clock.TickCountMilliseconds);
        _host = host;
        _clock = clock;
        _idleLadder = idleLadder;
        _clickPolicy = clickPolicy;
        _hourlyWave = hourlyWave;
    }

    public PetAbsencePolicy Absence { get; }
    private readonly ClickReactionPolicy _naturalClicks = ClickReactionPolicy.ForNaturalTouch();
    public bool NaturalTouch { get; private set; }
    public bool ReturningInteraction { get; private set; }

    private void MarkVisit() =>
        ReturningInteraction = Absence.Interacted(_clock.TickCountMilliseconds);

    public void SetNaturalTouch(bool enabled)
    {
        NaturalTouch = enabled;
        _clickPolicy.Reset();
        _naturalClicks.Reset();
    }

    private long _sleepStarted;
    internal (SleepPhase Phase, TimeSpan? Remaining) SleepPresentation(bool enabled) =>
        SleepPhases.At(_clock.TickCountMilliseconds - _sleepStarted, enabled);

    public PetState State { get; private set; } = PetState.Suspended;

    public InteractionKind Interaction { get; private set; }

    // 按下滑鼠到判定點擊或拖曳之間為 true，期間暫停漫遊與睡意階梯。
    public bool IsPressPending { get; set; }

    // 第一次顯示後的打招呼是否已經處理過。
    public bool HasGreeted { get; private set; }

    public void TransitionTo(
        PetState next,
        InteractionKind interaction = InteractionKind.Click)
    {
        if (next != PetState.Suspended && !_host.IsWindowAvailable)
        {
            next = PetState.Suspended;
        }

        if (next == PetState.Interacting)
        {
            Interaction = interaction;

            if (interaction == InteractionKind.Wave)
            {
                // 任何一次揮手都算這個整點處理過，避免整點規則重複揮手。
                _hourlyWave.MarkHandled(_clock.Now);
            }
        }

        _host.ExitState(State);
        if (next == PetState.Sleeping && State != PetState.Sleeping)
            _sleepStarted = _clock.TickCountMilliseconds;
        State = next;
        _host.EnterState(next, interaction);
    }

    // 視窗顯示、隱藏或最小化後呼叫。
    public void SyncWindowAvailability()
    {
        bool available = _host.IsWindowAvailable;

        if (!available && State != PetState.Suspended)
        {
            TransitionTo(PetState.Suspended);
        }
        else if (available && State == PetState.Suspended)
        {
            // 叫回後重新計時，不會立刻睡著；第一次顯示之後的叫回會揮手。
            _clock.MarkInteraction();

            if (HasGreeted)
            {
                TransitionTo(PetState.Interacting, InteractionKind.Wave);
            }
            else
            {
                TransitionTo(PetState.Idle);
            }
        }
    }

    // 第一次顯示完成：打招呼一次；之後叫回由 SyncWindowAvailability 揮手。
    public void ContentRendered()
    {
        SyncWindowAvailability();
        HasGreeted = true;

        if (State == PetState.Idle)
        {
            TransitionTo(PetState.Interacting, InteractionKind.Wave);
        }
    }

    // 滑鼠按下。captured 表示是否成功捕捉滑鼠（成功才會進入按下判定期間）。
    public void PressStarted(bool captured)
    {
        // 點擊與拖曳都從按下開始，算作互動。
        _clock.MarkInteraction();
        IsPressPending = captured;

        // 走路時按下左鍵立即停步，掉落中按下則在半空接住她。
        // 進行中的 Interacting 則等判定結果。
        if (State == PetState.Walking || State == PetState.Falling)
        {
            TransitionTo(PetState.Idle);
        }
    }

    // 放開滑鼠且構成點擊。
    // zone 是點擊位置。叫醒與生氣不分位置；一般點擊在頭上時變成摸頭。
    public void Clicked(TouchZone zone = TouchZone.Body)
    {
        MarkVisit();
        bool sleeping = State == PetState.Sleeping;
        bool angry = State == PetState.Interacting && Interaction == InteractionKind.Angry;
        var choice = NaturalTouch
            ? _naturalClicks.DecideNatural(sleeping, angry, _clock.TickCountMilliseconds)
            : _clickPolicy.Decide(sleeping, angry, _clock.TickCountMilliseconds);
        if (choice == ClickReaction.Suppressed)
            return;
        InteractionKind reaction = choice switch
        {
            ClickReaction.WakeUp => InteractionKind.WakeUp,
            ClickReaction.Angry => InteractionKind.Angry,
            _ => InteractionKind.Click
        };

        if (reaction == InteractionKind.Click && zone == TouchZone.Head)
        {
            reaction = InteractionKind.HeadPat;
        }

        TransitionTo(PetState.Interacting, reaction);
    }

    // 沒有構成點擊或拖曳：有進行中的反應就等它結束，睡著就繼續睡，
    // 否則回 Idle 並重新計時。
    public void PressEndedWithoutClick()
    {
        if (State != PetState.Interacting &&
            State != PetState.Sleeping &&
            State != PetState.Suspended)
        {
            TransitionTo(PetState.Idle);
        }
    }

    public void DragStarted()
    {
        MarkVisit();
        TransitionTo(PetState.Dragging);
    }

    // 拖曳結束。拖曳期間若已隱藏或最小化，保持 Suspended；放在半空中就掉下來。
    public void DragEnded()
    {
        if (State == PetState.Dragging)
        {
            bool falls = _host.IsWindowAvailable && _host.TryStartFall();
            TransitionTo(falls ? PetState.Falling : PetState.Idle);
        }
    }

    // 落到地面：先播落地動畫，到期後回 Idle。
    public void FallLanded()
    {
        if (State == PetState.Falling)
        {
            TransitionTo(PetState.Interacting, InteractionKind.Landing);
        }
    }

    // 互動反應計時到期。回傳 false 表示目前不是 Interacting，呼叫端應停止計時器。
    public bool InteractionTimerElapsed()
    {
        if (State != PetState.Interacting)
        {
            return false;
        }

        TransitionTo(PetState.Idle);
        return true;
    }

    internal TimeOnly LocalTime => TimeOnly.FromDateTime(_clock.Now);

    // Idle、Reading、Sad：還要多久進入下一階（依距離上次互動的時間計算）。
    // 不在階梯上時為零。走路期間計時器停止，走完回到 Idle 時重新計算，
    // 所以漫遊不會重置計時。
    internal TimeSpan TimeUntilReading =>
        _idleLadder.Remaining(IdleStage.Idle, _clock.SinceLastInteraction) ?? TimeSpan.Zero;

    public TimeSpan SleepCountdownRemaining() =>
        ToIdleStage(State) is { } stage
            ? _idleLadder.Remaining(stage, _clock.SinceLastInteraction)
                ?? TimeSpan.Zero
            : TimeSpan.Zero;

    public SleepTickResult SleepTimerElapsed()
    {
        if (ToIdleStage(State) is not { } stage ||
            !_idleLadder.TryGetNext(stage, out TimeSpan threshold, out IdleStage next))
        {
            return SleepTickResult.Ignored;
        }

        // 滑鼠按下判定期間或剛互動過，就重新計算剩餘時間。
        if (IsPressPending || _clock.SinceLastInteraction < threshold)
        {
            return SleepTickResult.Recount;
        }

        // 要開始休息之前，先走到休息地點。走到之後回到 Idle，睡意階梯會立刻再次到期，
        // 那時 TryStartRestWalk 回傳 false，就會正式進入看書。
        if (next == IdleStage.Reading && _host.TryStartRestWalk())
        {
            TransitionTo(PetState.Walking);
            return SleepTickResult.Advanced;
        }

        TransitionTo(ToPetState(next));
        return SleepTickResult.Advanced;
    }

    // 定期呼叫：整點揮手只在 Idle 且沒有按著滑鼠時觸發。
    public void HourlyWaveTick()
    {
        if (_hourlyWave.ShouldWave(
                _clock.Now,
                canWave: State == PetState.Idle && !IsPressPending))
        {
            TransitionTo(PetState.Interacting, InteractionKind.Wave);
        }
    }

    // 定期呼叫：待機小動作只在 Idle 且沒有按著滑鼠時發生，否則這次略過。
    public void IdleActionTick()
    {
        if (State == PetState.Idle && !IsPressPending)
        {
            TransitionTo(PetState.Interacting, InteractionKind.IdleAction);
        }
    }

    // 走路走到螢幕邊緣：停下來張望，到期後回 Idle。只有走路中才算。
    public void EdgeReached()
    {
        if (State == PetState.Walking)
        {
            TransitionTo(PetState.Interacting, InteractionKind.EdgePeek);
        }
    }

    // 拖曳中、掉落中與隱藏時不能餵食。
    public bool CanBeFed =>
        State is not (PetState.Dragging or PetState.Falling or PetState.Suspended);

    // 餵食算作互動；睡著時會醒來。
    public void Fed()
    {
        if (CanBeFed)
        {
            _clock.MarkInteraction();
            MarkVisit();
            TransitionTo(PetState.Interacting, InteractionKind.Feeding);
        }
    }

    // 定期呼叫：自言自語只在 Idle 且沒有按著滑鼠時發生，否則這次略過。
    public void ChatterTick()
    {
        if (State == PetState.Idle && !IsPressPending)
        {
            TransitionTo(PetState.Interacting, InteractionKind.Chat);
        }
    }

    internal static IdleStage? ToIdleStage(PetState state) => state switch
    {
        PetState.Idle => IdleStage.Idle,
        PetState.Reading => IdleStage.Reading,
        PetState.Sad => IdleStage.Sad,
        _ => null
    };

    internal static PetState ToPetState(IdleStage stage) => stage switch
    {
        IdleStage.Reading => PetState.Reading,
        IdleStage.Sad => PetState.Sad,
        IdleStage.Sleeping => PetState.Sleeping,
        _ => PetState.Idle
    };
}
