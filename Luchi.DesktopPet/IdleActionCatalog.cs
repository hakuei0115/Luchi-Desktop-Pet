namespace Luchi.DesktopPet;

internal readonly record struct IdleActionFrame(string Sprite, int MinHoldMs, int? MaxHoldMs = null)
{
    internal int HoldMilliseconds(Func<int, int> next) =>
        MaxHoldMs is int max ? MinHoldMs + next(max - MinHoldMs + 1) : MinHoldMs;
}

internal static class IdleActionCatalog
{
    internal const string ThinkingSprite = "thinking";

    internal static IReadOnlyList<IReadOnlyList<IdleActionFrame>> Actions { get; } =
    [
        [new("yawn-1", 500), new("yawn-2", 1200), new("yawn-3", 700)],
        [new("stretch-1", 500), new("stretch-2", 1300), new("stretch-3", 500)],
        [new("look-1", 900), new("look-2", 1100), new("look-1", 500)],
        [new(ThinkingSprite, 2000, 3000)]
    ];

    internal static int Pick(int? last, Func<int, int> next) =>
        NoRepeat.Pick(Actions.Count, last, next);
}
