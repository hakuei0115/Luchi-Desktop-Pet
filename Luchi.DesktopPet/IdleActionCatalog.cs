namespace Luchi.DesktopPet;

internal readonly record struct IdleActionFrame(string Sprite, int MinHoldMs, int? MaxHoldMs = null)
{
    internal int HoldMilliseconds(Func<int, int> next) =>
        MaxHoldMs is int max ? MinHoldMs + next(max - MinHoldMs + 1) : MinHoldMs;
}

internal static class IdleActionCatalog
{
    internal const int HugChickMinMs = 4000, HugChickMaxMs = 6000;
    internal const int StargazeMinMs = 5000, StargazeMaxMs = 7000;
    internal static readonly TimeOnly StargazeStart = new(18, 0), StargazeEnd = new(5, 0);
    internal const string ThinkingSprite = "thinking";

    internal static IReadOnlyList<IReadOnlyList<IdleActionFrame>> Actions { get; } =
    [
        [new("yawn-1", 500), new("yawn-2", 1200), new("yawn-3", 700)],
        [new("stretch-1", 500), new("stretch-2", 1300), new("stretch-3", 500)],
        [new("look-1", 900), new("look-2", 1100), new("look-1", 500)],
        [new(ThinkingSprite, 2000, 3000)],
        [new("sit-rest", 4000)],
        [new("prone-rest", 6000)],
        [new("hug-chick", HugChickMinMs, HugChickMaxMs)],
        [new("stargaze", StargazeMinMs, StargazeMaxMs)]
    ];

    internal static int Pick(int? last, Func<int, int> next, bool grounded, TimeSpan untilReading,
        bool sitEnabled, bool proneEnabled, bool hugChickEnabled, bool stargazeEnabled, TimeOnly localTime)
    {
        var eligible = Enumerable.Range(0, Actions.Count).Where(index =>
        {
            var frame = Actions[index][0];
            bool? enabled = frame.Sprite switch
            {
                "sit-rest" => sitEnabled,
                "prone-rest" => proneEnabled,
                "hug-chick" => hugChickEnabled,
                "stargaze" => stargazeEnabled && localTime.IsBetween(StargazeStart, StargazeEnd),
                _ => null
            };
            return enabled == null || (enabled.Value && grounded &&
                untilReading >= TimeSpan.FromMilliseconds(frame.MaxHoldMs ?? frame.MinHoldMs));
        }).ToArray();
        int previous = Array.IndexOf(eligible, last ?? -1);
        return eligible[NoRepeat.Pick(eligible.Length, previous, next)];
    }
}
