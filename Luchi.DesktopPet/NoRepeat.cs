namespace Luchi.DesktopPet;

// 從 count 個選項裡隨機挑一個，但不會連續挑到同一個。純函式，隨機來源由呼叫端提供。
internal static class NoRepeat
{
    // last 是上一次挑到的索引（沒有就傳 null）。next(n) 回傳 0 到 n-1。
    internal static int Pick(int count, int? last, Func<int, int> next)
    {
        if (count <= 1)
        {
            return 0;
        }

        if (last is not { } previous || previous < 0 || previous >= count)
        {
            return Math.Clamp(next(count), 0, count - 1);
        }

        // 從「不含上一個」的 count-1 個裡抽。
        int index = Math.Clamp(next(count - 1), 0, count - 2);
        return index >= previous ? index + 1 : index;
    }
}
