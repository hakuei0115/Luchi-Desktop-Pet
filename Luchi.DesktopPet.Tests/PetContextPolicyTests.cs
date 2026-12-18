namespace Luchi.DesktopPet.Tests;

public class PetContextPolicyTests
{
    [Theory]
    [InlineData(0, "LateNight")]
    [InlineData(4, "LateNight")]
    [InlineData(5, "Morning")]
    [InlineData(10, "Morning")]
    [InlineData(11, "Noon")]
    [InlineData(13, "Noon")]
    [InlineData(14, "Chat")]
    [InlineData(16, "Chat")]
    [InlineData(17, "Evening")]
    [InlineData(20, "Evening")]
    [InlineData(21, "Chat")]
    [InlineData(22, "Chat")]
    [InlineData(23, "LateNight")]
    public void LocalHourSelectsPool(int hour, string expected) =>
        Assert.Equal(expected, PetContextPolicy.Line(DialogueKind.Chat, true, false, false, hour, () => 0).ToString());

    [Theory]
    [InlineData(0.349999, true)]
    [InlineData(0.35, false)]
    [InlineData(0.350001, false)]
    public void DefaultChanceSelectsTimeOfDayOrOriginalPool(double sample, bool useTimeOfDay)
    {
        foreach (var baseline in new[] { DialogueKind.Click, DialogueKind.Chat })
        {
            var line = PetContextPolicy.Line(baseline, true, false, false, 12, () => sample);
            Assert.Equal(useTimeOfDay ? DialogueKind.Noon : baseline, line);
        }
    }

    [Fact]
    public void ChanceCanDisableOrGuaranteeTimeOfDay()
    {
        Assert.Equal(DialogueKind.Chat, PetContextPolicy.Line(DialogueKind.Chat,
            true, false, false, 18, () => 0, chance: 0));
        Assert.Equal(DialogueKind.Evening, PetContextPolicy.Line(DialogueKind.Click,
            true, false, false, 18, () => 0.999999, chance: 1));
    }

    private static double UnexpectedSample() => throw new InvalidOperationException("Unexpected time-of-day draw.");

    [Fact]
    public void OnlyFirstVisitAfterAbsenceWelcomesEvenWithZeroChance()
    {
        var absence = new PetAbsencePolicy(0);
        long now = PetAbsencePolicy.DelayMs;
        Assert.Equal(DialogueKind.WelcomeBack, PetContextPolicy.Line(DialogueKind.Click,
            true, false, absence.Interacted(now), 8, UnexpectedSample, chance: 0));
        Assert.Equal(DialogueKind.Morning, PetContextPolicy.Line(DialogueKind.Click,
            true, false, absence.Interacted(now + 1), 8, () => 0));
    }

    [Fact]
    public void WelcomeRespectsMuteOptionAndSpecialReactions()
    {
        foreach (var kind in new[] { DialogueKind.Angry, DialogueKind.Full, DialogueKind.AteCake })
            Assert.Equal(kind, PetContextPolicy.Line(kind, true, false, true, 8, UnexpectedSample));
        Assert.Equal(DialogueKind.WelcomeBack, PetContextPolicy.Line(DialogueKind.WakeUp, true, false, true, 8, UnexpectedSample));
        Assert.Equal(DialogueKind.Click, PetContextPolicy.Line(DialogueKind.Click, false, false, true, 8, UnexpectedSample));
        Assert.Equal(DialogueKind.Click, PetContextPolicy.Line(DialogueKind.Click, true, true, true, 8, UnexpectedSample));
        Assert.Equal(DialogueKind.Hungry, PetContextPolicy.Line(DialogueKind.Hungry, true, false, false, 8, UnexpectedSample));
        Assert.Equal(DialogueKind.Chat, PetContextPolicy.Line(DialogueKind.Chat, true, false, false, 15, UnexpectedSample));
    }

    [Theory]
    [InlineData(80, 29, 1.15, 0.90)]
    [InlineData(80, 30, 1, 1)]
    [InlineData(80, 80, 1, 1)]
    [InlineData(80, 81, 0.90, 1)]
    [InlineData(20, 10, 1.15, 0.80)]
    public void MoodAndHungerShareOneSpeedFactor(double food, double mood, double interval, double speed)
    {
        var care = new PetCare(food, mood);
        Assert.Equal(interval, PetContextPolicy.ActionInterval(true, care));
        Assert.Equal(speed, PetContextPolicy.WalkSpeed(true, care));
        Assert.Equal(1, PetContextPolicy.ActionInterval(false, care));
        Assert.Equal(care.WalkSpeedFactor, PetContextPolicy.WalkSpeed(false, care));
    }
}
