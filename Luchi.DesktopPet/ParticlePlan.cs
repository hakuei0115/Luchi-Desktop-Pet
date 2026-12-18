namespace Luchi.DesktopPet;

internal enum ParticleKind { None, Hearts, Sparkles, Steam, Stars }

// 座標為 280 DIP 畫布上的起點。每次只播放一組，另外保留最多三個原圖 Z 的空間。
internal readonly record struct ParticleSpec(double X, double Y, double Size, double Drift, double Rise,
    int DelayMs, int DurationMs);

internal static class ParticlePlan
{
    internal static ParticleKind For(InteractionKind interaction, PetFood food, FeedResult result, bool stargaze) =>
        interaction switch
        {
            InteractionKind.HeadPat => ParticleKind.Hearts,
            InteractionKind.Feeding when result == FeedResult.Ate =>
                food == PetFood.Tea ? ParticleKind.Steam : ParticleKind.Sparkles,
            InteractionKind.IdleAction when stargaze => ParticleKind.Stars,
            _ => ParticleKind.None
        };

    private static readonly ParticleSpec[] Hearts =
    [
        new(69, 66, 0.83, -10, 31, 90, 980), new(225, 69, 0.68, 8, 25, 240, 900),
        new(85, 50, 0.55, 3, 30, 435, 940)
    ];
    private static readonly ParticleSpec[] Sparkles =
    [
        new(119, 145, 0.75, -4, 9, 110, 790), new(175, 149, 0.85, 5, 10, 280, 810),
        new(164, 130, 0.55, 2, 7, 450, 700)
    ];
    private static readonly ParticleSpec[] Steam =
    [
        new(146, 140, 0.75, -3, 17, 100, 1050), new(152, 140, 0.65, 3, 16, 445, 1100),
        new(147, 140, 0.65, -2, 19, 960, 1150)
    ];
    private static readonly ParticleSpec[] Stars =
    [
        new(233.6, 57.5, 1.02, 0, 0, 120, 1120), new(226, 67.5, 0.75, 0, 0, 635, 1040)
    ];

    internal static IReadOnlyList<ParticleSpec> Get(ParticleKind kind) => kind switch
    {
        ParticleKind.Hearts => Hearts,
        ParticleKind.Sparkles => Sparkles,
        ParticleKind.Steam => Steam,
        ParticleKind.Stars => Stars,
        _ => Array.Empty<ParticleSpec>()
    };
}
