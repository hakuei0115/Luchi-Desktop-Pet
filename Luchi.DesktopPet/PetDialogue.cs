namespace Luchi.DesktopPet;

internal enum DialogueKind
{
    Click,
    Seeking,
    Morning,
    Noon,
    Evening,
    LateNight,
    WelcomeBack,
    HeadPat,
    WakeUp,
    Angry,
    Sad,
    Chat,
    // 照顧系統
    Hungry,
    Gloomy,
    Cheerful,
    Full,
    AteRiceBall,
    AteCake,
    DrankTea,
    HugChick,
    Stargaze
}

// 露希的台詞。每種情境有一組，隨機挑一句，同一情境不會連續說同一句。
// 隨機來源由呼叫端提供（next(n) 回傳 0 到 n-1），測試時可以固定。
internal sealed class PetDialogue
{
    private static readonly Dictionary<DialogueKind, string[]> Pools = new()
    {
        [DialogueKind.Stargaze] = ["今晚的星星很亮喔。", "主人，要不要一起看？"],
        [DialogueKind.HugChick] = ["噗噗今天也很軟呢。", "主人，抱著噗噗最安心了。"],
        [DialogueKind.Morning] = ["早安，今天讀哪一頁呢？", "主人早，茶剛泡好喔。"],
        [DialogueKind.Noon] = ["主人，午飯吃了嗎？", "中午了，我們歇一會兒吧。"],
        [DialogueKind.Evening] = ["天色暗了，我陪你坐一會兒。", "傍晚的雲像一小塊蛋糕。"],
        [DialogueKind.LateNight] = ["夜深了，書籤放這裡吧。", "星星也在陪主人呢。"],
        [DialogueKind.WelcomeBack] = ["回來啦，我替你留了位置。", "主人回來了，想聽個故事嗎？"],
        [DialogueKind.Seeking] = ["主人，你在這裡嗎？", "我想找主人說說話。"],
        [DialogueKind.Click] =
        [
            "主人，怎麼了？",
            "有什麼事嗎？",
            "呀，戳到我了～",
            "嗯？在叫我嗎？",
            "我在這裡喔。"
        ],
        [DialogueKind.HeadPat] =
        [
            "嘿嘿，好舒服～",
            "摸摸頭…再多一點～",
            "主人今天也辛苦了。",
            "被摸頭了，好開心！"
        ],
        [DialogueKind.WakeUp] =
        [
            "唔…主人？",
            "嗯…天亮了嗎…",
            "唔…我沒有偷睡喔…"
        ],
        [DialogueKind.Angry] =
        [
            "不要一直戳啦！",
            "再戳我要生氣囉！",
            "好了好了，夠了啦！"
        ],
        [DialogueKind.Sad] =
        [
            "主人…不理我嗎？",
            "好無聊喔…",
            "主人是不是忘記我了…"
        ],
        [DialogueKind.Chat] =
        [
            "今天也要加油喔！",
            "要記得喝水喔～",
            "眼睛累了就看看遠方吧。",
            "主人在忙什麼呢？",
            "我會在這裡陪著你。",
            "坐太久了，起來動一動吧。"
        ],
        [DialogueKind.Hungry] =
        [
            "肚子餓了…",
            "主人，有沒有點心呀？",
            "咕嚕嚕…剛剛那不是我喔。"
        ],
        [DialogueKind.Gloomy] =
        [
            "唉…",
            "今天有點提不起勁…",
            "可以陪我一下嗎…"
        ],
        [DialogueKind.Cheerful] =
        [
            "今天心情超好的！",
            "有主人在真好～",
            "哼哼～♪"
        ],
        [DialogueKind.Full] =
        [
            "吃不下了～",
            "肚子圓滾滾的了…",
            "等一下再吃好不好？"
        ],
        [DialogueKind.AteRiceBall] =
        [
            "吃了飯糰，好有飽足感！",
            "飯糰好好吃～",
            "謝謝主人的飯糰。"
        ],
        [DialogueKind.AteCake] =
        [
            "是蛋糕！我最喜歡了！",
            "蛋糕好幸福～",
            "主人怎麼知道我想吃蛋糕！"
        ],
        [DialogueKind.DrankTea] =
        [
            "喝口茶，好放鬆～",
            "這茶好香喔。",
            "主人也要記得喝水喔。"
        ]
    };

    private readonly Func<int, int> _next;
    private const int OffPercent = 0, LowPercent = 10, MediumPercent = 25, HighPercent = 40;

    internal static bool ShouldSpeakOnEntry(ChatterFrequency frequency, Func<int, int> next)
    {
        int percent = frequency switch
        {
            ChatterFrequency.Low => LowPercent,
            ChatterFrequency.Medium => MediumPercent,
            ChatterFrequency.High => HighPercent,
            _ => OffPercent
        };
        return percent > 0 && next(100) < percent;
    }

    private readonly Dictionary<DialogueKind, int> _last = [];

    public PetDialogue(Func<int, int> next)
    {
        _next = next;
    }

    internal static IReadOnlyList<string> Lines(DialogueKind kind) => Pools[kind];

    public string Pick(DialogueKind kind)
    {
        string[] pool = Pools[kind];
        int? last = _last.TryGetValue(kind, out int previous) ? previous : null;
        int index = NoRepeat.Pick(pool.Length, last, _next);

        _last[kind] = index;
        return pool[index];
    }
}
