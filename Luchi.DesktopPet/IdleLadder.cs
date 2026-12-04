namespace Luchi.DesktopPet;

internal enum IdleStage
{
    Idle,
    Reading,
    Sad,
    Sleeping
}

// 久未互動的階梯：Idle → Reading → Sad → Sleeping。
// 每個門檻都是「距離上次互動」的累計時間，不是上一階之後再等多久。
// 不依賴視窗或計時器，時間由呼叫端傳入。
internal sealed class IdleLadder
{
    public static IdleLadder Default { get; } = new(
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(3),
        TimeSpan.FromMinutes(5));

    private readonly TimeSpan _reading;
    private readonly TimeSpan _sad;
    private readonly TimeSpan _sleeping;

    public IdleLadder(TimeSpan reading, TimeSpan sad, TimeSpan sleeping)
    {
        if (reading <= TimeSpan.Zero || sad <= reading || sleeping <= sad)
        {
            throw new ArgumentException(
                "門檻必須為正數且依序遞增（Reading < Sad < Sleeping）。");
        }

        _reading = reading;
        _sad = sad;
        _sleeping = sleeping;
    }

    // 目前階段的下一階與其門檻。已經睡著則沒有下一階。
    public bool TryGetNext(
        IdleStage current,
        out TimeSpan threshold,
        out IdleStage next)
    {
        switch (current)
        {
            case IdleStage.Idle:
                threshold = _reading;
                next = IdleStage.Reading;
                return true;

            case IdleStage.Reading:
                threshold = _sad;
                next = IdleStage.Sad;
                return true;

            case IdleStage.Sad:
                threshold = _sleeping;
                next = IdleStage.Sleeping;
                return true;

            default:
                threshold = TimeSpan.Zero;
                next = current;
                return false;
        }
    }

    // 還要多久進入下一階；已到期回傳零。已經睡著則回傳 null。
    public TimeSpan? Remaining(IdleStage current, TimeSpan sinceLastInteraction)
    {
        if (!TryGetNext(current, out TimeSpan threshold, out _))
        {
            return null;
        }

        TimeSpan remaining = threshold - sinceLastInteraction;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }
}
