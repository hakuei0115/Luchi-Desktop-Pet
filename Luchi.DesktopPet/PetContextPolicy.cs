namespace Luchi.DesktopPet;

internal static class PetContextPolicy
{
    private const double TimeOfDayChance = 0.35;
    private const double GloomyInterval = 1.15, CheerfulInterval = 0.90, GloomySpeed = 0.90;

    public static double ActionInterval(bool enabled, PetCare care) =>
        !enabled ? 1 : care.IsGloomy ? GloomyInterval : care.IsCheerful ? CheerfulInterval : 1;

    public static double WalkSpeed(bool enabled, PetCare care) =>
        Math.Min(care.WalkSpeedFactor, enabled && care.IsGloomy ? GloomySpeed : 1);

    public static DialogueKind Line(DialogueKind baseline, bool enabled, bool muted, bool returning,
        int hour, Func<double> nextDouble, double chance = TimeOfDayChance)
    {
        if (!enabled || muted)
            return baseline;
        if (returning && baseline is DialogueKind.Click or DialogueKind.HeadPat or
            DialogueKind.WakeUp or DialogueKind.Gloomy)
            return DialogueKind.WelcomeBack;
        if (baseline is not (DialogueKind.Click or DialogueKind.Chat))
            return baseline;
        var timeOfDay = hour switch
        {
            >= 5 and < 11 => DialogueKind.Morning,
            >= 11 and < 14 => DialogueKind.Noon,
            >= 17 and < 21 => DialogueKind.Evening,
            >= 23 or < 5 => DialogueKind.LateNight,
            _ => baseline
        };
        return timeOfDay != baseline && nextDouble() < chance ? timeOfDay : baseline;
    }
}
