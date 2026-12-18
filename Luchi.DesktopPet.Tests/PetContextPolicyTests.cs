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
        Assert.Equal(expected, PetContextPolicy.Line(DialogueKind.Chat, true, false, false, hour).ToString());

    [Fact]
    public void WelcomeRespectsMuteOptionAndSpecialReactions()
    {
        foreach (var kind in new[] { DialogueKind.Angry, DialogueKind.Full, DialogueKind.AteCake })
            Assert.Equal(kind, PetContextPolicy.Line(kind, true, false, true, 8));
        Assert.Equal(DialogueKind.WelcomeBack, PetContextPolicy.Line(DialogueKind.WakeUp, true, false, true, 8));
        Assert.Equal(DialogueKind.Click, PetContextPolicy.Line(DialogueKind.Click, false, false, true, 8));
        Assert.Equal(DialogueKind.Click, PetContextPolicy.Line(DialogueKind.Click, true, true, true, 8));
        Assert.Equal(DialogueKind.Hungry, PetContextPolicy.Line(DialogueKind.Hungry, true, false, false, 8));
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
