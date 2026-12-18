namespace Luchi.DesktopPet;

internal enum PetFood
{
    RiceBall,
    Cake,
    Tea
}

internal enum FeedResult
{
    Ate,
    // 太飽了，吃不下，數值不變。
    Full,
    // 同一種食物剛吃過，什麼都不發生。
    CoolingDown
}

// 照顧系統的規則：飽足與心情（0～100）。不依賴視窗，時間由呼叫端提供。
// 只在她醒著且視窗顯示時由呼叫端呼叫 Tick；不會死亡，也不扣關機期間的數值。
internal sealed class PetCare
{
    public const double Max = 100;
    public const double DefaultSatiety = 80;
    public const double DefaultMood = 70;

    // 多久減 1。
    private const double SatietySecondsPerPoint = 180;
    private const double MoodSecondsPerPoint = 240;
    // 難過時、肚子餓時心情額外下降。
    private const double SadMoodSecondsPerPoint = 60;
    private const double HungryMoodSecondsPerPoint = 240;

    private const double HungryBelow = 25;
    private const double GloomyBelow = 30;
    private const double CheerfulAbove = 80;
    private const double FullFrom = 95;
    private const double HungryWalkFactor = 0.8;
    private const double FavoriteBonus = 5;
    public const PetFood Favorite = PetFood.Cake;
    public static readonly TimeSpan FoodCooldown = TimeSpan.FromSeconds(30);

    private readonly Dictionary<PetFood, DateTime> _lastFed = [];

    public PetCare(double satiety = DefaultSatiety, double mood = DefaultMood)
    {
        Satiety = Clamp(satiety, DefaultSatiety);
        Mood = Clamp(mood, DefaultMood);
    }

    public double Satiety { get; private set; }

    public double Mood { get; private set; }

    public bool IsHungry => Satiety < HungryBelow;

    public bool IsGloomy => Mood < GloomyBelow;

    public bool IsCheerful => Mood > CheerfulAbove;

    public double WalkSpeedFactor => IsHungry ? HungryWalkFactor : 1;

    public void Tick(TimeSpan elapsed, bool isSad)
    {
        double seconds = elapsed.TotalSeconds;
        double moodLoss = seconds / MoodSecondsPerPoint;

        if (isSad)
        {
            moodLoss += seconds / SadMoodSecondsPerPoint;
        }

        if (IsHungry)
        {
            moodLoss += seconds / HungryMoodSecondsPerPoint;
        }

        Satiety = Clamp(Satiety - seconds / SatietySecondsPerPoint, Satiety);
        Mood = Clamp(Mood - moodLoss, Mood);
    }

    private const long TouchMoodCooldownMs = 30_000;
    private long _nextPatMood, _nextAngryMood;

    public bool ApplyNaturalTouch(InteractionKind kind, long now)
    {
        if (kind == InteractionKind.HeadPat && now >= _nextPatMood)
        {
            _nextPatMood = now + TouchMoodCooldownMs;
            AddMood(1);
            return true;
        }
        if (kind == InteractionKind.Angry && now >= _nextAngryMood)
        {
            _nextAngryMood = now + TouchMoodCooldownMs;
            AddMood(-1);
            return true;
        }
        return false;
    }

    public void Clicked() => AddMood(1);

    public void HeadPatted() => AddMood(3);

    public void Annoyed() => AddMood(-5);

    public bool IsCoolingDown(PetFood food, DateTime now) =>
        _lastFed.TryGetValue(food, out DateTime last) && now - last < FoodCooldown;

    public static (string Sprite, DialogueKind Line) FeedingFeedback(PetFood food, FeedResult result) =>
        (result, food) switch
        {
            (FeedResult.Full, _) => ("idle", DialogueKind.Full),
            (FeedResult.Ate, PetFood.RiceBall) => ("eat-riceball", DialogueKind.AteRiceBall),
            (FeedResult.Ate, PetFood.Cake) => ("eat-cake", DialogueKind.AteCake),
            (FeedResult.Ate, PetFood.Tea) => ("drink-tea", DialogueKind.DrankTea),
            _ => throw new InvalidOperationException("只有已進食或吃飽才顯示餵食回饋。")
        };

    public FeedResult Feed(PetFood food, DateTime now)
    {
        if (IsCoolingDown(food, now))
        {
            return FeedResult.CoolingDown;
        }

        if (Satiety >= FullFrom)
        {
            return FeedResult.Full;
        }

        var (satiety, mood) = food switch
        {
            PetFood.RiceBall => (40.0, 2.0),
            PetFood.Cake => (25.0, 5.0),
            _ => (25.0, 3.0)
        };

        _lastFed[food] = now;
        Satiety = Clamp(Satiety + satiety, Satiety);
        AddMood(food == Favorite ? mood + FavoriteBonus : mood);
        return FeedResult.Ate;
    }

    // 被點時說什麼：心情低落時換成低落的台詞。
    public DialogueKind ClickLine() =>
        IsGloomy ? DialogueKind.Gloomy : DialogueKind.Click;

    // 自言自語說什麼。roll 是 [0, 1) 的亂數：餓了、心情好時各有一半機率提起。
    public DialogueKind ChatLine(double roll)
    {
        if (IsHungry && roll < 0.5)
        {
            return DialogueKind.Hungry;
        }

        if (IsGloomy)
        {
            return DialogueKind.Gloomy;
        }

        return IsCheerful && roll >= 0.5 ? DialogueKind.Cheerful : DialogueKind.Chat;
    }

    private void AddMood(double amount) => Mood = Clamp(Mood + amount, Mood);

    private static double Clamp(double value, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, 0, Max) : fallback;
}
