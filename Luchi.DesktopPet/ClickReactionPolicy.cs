namespace Luchi.DesktopPet;

internal enum ClickReaction
{
    Click,
    WakeUp,
    Angry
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

        _recentClicks.Enqueue(nowMilliseconds);

        while (_recentClicks.Count > 0 &&
               nowMilliseconds - _recentClicks.Peek() > _windowMilliseconds)
        {
            _recentClicks.Dequeue();
        }

        if (_recentClicks.Count >= _threshold)
        {
            _recentClicks.Clear();
            return ClickReaction.Angry;
        }

        return ClickReaction.Click;
    }

    public void Reset() => _recentClicks.Clear();
}
