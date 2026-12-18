namespace Luchi.DesktopPet;

internal enum ClickReaction
{
    Click,
    WakeUp,
    Angry,
    Suppressed
}

// 決定一次點擊要觸發哪種反應。
// 叫醒睡著的露希不算連點；window 內累計 threshold 次點擊就生氣，
// 生氣期間繼續點擊會維持生氣。時間由呼叫端傳入（毫秒），方便測試。
internal sealed class ClickReactionPolicy
{
    private readonly int _threshold;
    private readonly long _windowMilliseconds;
    private readonly Queue<long> _recentClicks = new();

    public ClickReactionPolicy(int threshold, TimeSpan window)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(threshold, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            window,
            TimeSpan.Zero);

        _threshold = threshold;
        _windowMilliseconds = (long)window.TotalMilliseconds;
    }

    public ClickReaction Decide(
        bool isSleeping,
        bool isAngry,
        long nowMilliseconds)
    {
        if (isSleeping)
        {
            _recentClicks.Clear();
            return ClickReaction.WakeUp;
        }

        if (isAngry)
        {
            return ClickReaction.Angry;
        }

        if (ReachedThreshold(nowMilliseconds))
        {
            _recentClicks.Clear();
            return ClickReaction.Angry;
        }

        return ClickReaction.Click;
    }

    private bool ReachedThreshold(long now)
    {
        _recentClicks.Enqueue(now);
        while (_recentClicks.Count > _threshold || now - _recentClicks.Peek() > _windowMilliseconds)
            _recentClicks.Dequeue();
        return _recentClicks.Count == _threshold;
    }

    private const int NaturalThreshold = 4;
    private const long ReactionCooldownMs = 600;
    private static readonly TimeSpan NaturalWindow = TimeSpan.FromSeconds(5);
    public static ClickReactionPolicy ForNaturalTouch() => new(NaturalThreshold, NaturalWindow);

    private long _nextReaction;
    public ClickReaction DecideNatural(bool sleeping, bool angry, long now)
    {
        // Register every click before limiting the presentation. Anger is never extended.
        if (sleeping)
        {
            Reset();
            _nextReaction = now + ReactionCooldownMs;
            return ClickReaction.WakeUp;
        }

        bool rapid = ReachedThreshold(now);
        if (angry || (!rapid && now < _nextReaction))
            return ClickReaction.Suppressed;
        _nextReaction = now + ReactionCooldownMs;
        if (rapid)
        {
            _recentClicks.Clear();
            return ClickReaction.Angry;
        }
        return ClickReaction.Click;
    }

    public void Reset()
    {
        _recentClicks.Clear();
        _nextReaction = 0;
    }
}
