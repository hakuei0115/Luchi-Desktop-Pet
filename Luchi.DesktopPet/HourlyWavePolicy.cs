namespace Luchi.DesktopPet;

// 整點揮手規則：每個整點最多揮手一次。
// 整點後 GraceMinutes 分鐘內若正好不方便揮手（走路、互動中），會在可以時補揮；
// 超過寬限時間就放棄這一次。時間由呼叫端傳入，方便測試。
internal sealed class HourlyWavePolicy
{
    public const int GraceMinutes = 5;

    private DateTime _handledHour;

    // startedAt 所在的整點視為已處理，所以啟動時不會因為整點規則重複揮手。
    public HourlyWavePolicy(DateTime startedAt)
    {
        MarkHandled(startedAt);
    }

    // 其他原因（啟動、叫回）已經揮過手時呼叫，避免同一個整點再揮一次。
    public void MarkHandled(DateTime now) => _handledHour = HourOf(now);

    // 定期呼叫。回傳 true 表示現在應該揮手（並已記錄這個整點處理過）。
    public bool ShouldWave(DateTime now, bool canWave)
    {
        DateTime hour = HourOf(now);

        if (hour == _handledHour)
        {
            return false;
        }

        if (now.Minute >= GraceMinutes)
        {
            _handledHour = hour;
            return false;
        }

        if (!canWave)
        {
            return false;
        }

        _handledHour = hour;
        return true;
    }

    private static DateTime HourOf(DateTime time) =>
        new(time.Year, time.Month, time.Day, time.Hour, 0, 0, time.Kind);
}
