namespace Luchi.DesktopPet;

internal enum DialogueKind
{
    Click,
    HeadPat,
    WakeUp,
    Angry,
    Sad,
    Chat
}

// 露希的台詞。每種情境有一組，隨機挑一句，同一情境不會連續說同一句。
// 隨機來源由呼叫端提供（next(n) 回傳 0 到 n-1），測試時可以固定。
internal sealed class PetDialogue
{
    private static readonly Dictionary<DialogueKind, string[]> Pools = new()
    {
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
        ]
    };

    private readonly Func<int, int> _next;
    private readonly Dictionary<DialogueKind, int> _last = [];

    public PetDialogue(Func<int, int> next)
    {
        _next = next;
    }

    internal static IReadOnlyList<string> Lines(DialogueKind kind) => Pools[kind];

    public string Pick(DialogueKind kind)
    {
        string[] pool = Pools[kind];
        int index;

        if (pool.Length > 1 && _last.TryGetValue(kind, out int last))
        {
            // 從「不含上一句」的 n-1 句裡抽。
            index = Math.Clamp(_next(pool.Length - 1), 0, pool.Length - 2);
            if (index >= last)
            {
                index++;
            }
        }
        else
        {
            index = Math.Clamp(_next(pool.Length), 0, pool.Length - 1);
        }

        _last[kind] = index;
        return pool[index];
    }
}
