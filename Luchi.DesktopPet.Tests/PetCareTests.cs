namespace Luchi.DesktopPet.Tests;

public class PetCareTests
{
    [Theory]
    [InlineData((int)PetFood.RiceBall, "eat-riceball", (int)DialogueKind.AteRiceBall)]
    [InlineData((int)PetFood.Cake, "eat-cake", (int)DialogueKind.AteCake)]
    [InlineData((int)PetFood.Tea, "drink-tea", (int)DialogueKind.DrankTea)]
    public void FeedingFeedback_SelectsPoseAndLine(int food, string sprite, int line)
    {
        Assert.Equal((sprite, (DialogueKind)line), PetCare.FeedingFeedback((PetFood)food, FeedResult.Ate));
        Assert.Equal(("idle", DialogueKind.Full), PetCare.FeedingFeedback((PetFood)food, FeedResult.Full));
    }

    [Fact]
    public void TouchMoodHasIndependentLimitsAcrossOptionChanges()
    {
        var care = new PetCare(mood: 50);
        Assert.True(care.ApplyNaturalTouch(InteractionKind.HeadPat, 0));
        Assert.False(care.ApplyNaturalTouch(InteractionKind.HeadPat, 29999));
        Assert.False(care.ApplyNaturalTouch(InteractionKind.Click, 1));
        Assert.True(care.ApplyNaturalTouch(InteractionKind.Angry, 10));
        Assert.False(care.ApplyNaturalTouch(InteractionKind.Angry, 20));
        Assert.True(care.ApplyNaturalTouch(InteractionKind.HeadPat, 30000));
        Assert.Equal(51, care.Mood);
    }

    private static readonly DateTime Now = new(2026, 12, 16, 10, 0, 0);

    [Fact]
    public void Tick_LowersBothSlowly()
    {
        var care = new PetCare(80, 70);

        care.Tick(TimeSpan.FromMinutes(12), isSad: false);

        Assert.Equal(76, care.Satiety, 6);
        Assert.Equal(67, care.Mood, 6);
    }

    [Fact]
    public void Tick_WhenSadOrHungry_LowersMoodFaster()
    {
        var sad = new PetCare(80, 70);
        var hungry = new PetCare(10, 70);

        sad.Tick(TimeSpan.FromMinutes(4), isSad: true);
        hungry.Tick(TimeSpan.FromMinutes(4), isSad: false);

        Assert.Equal(65, sad.Mood, 6);
        Assert.Equal(68, hungry.Mood, 6);
    }

    [Fact]
    public void Values_StayWithinRange()
    {
        var care = new PetCare(500, -20);
        Assert.Equal(100, care.Satiety);
        Assert.Equal(0, care.Mood);

        care.Tick(TimeSpan.FromDays(3), isSad: true);

        Assert.Equal(0, care.Satiety);
        Assert.Equal(0, care.Mood);
    }

    [Fact]
    public void Constructor_WithInvalidNumbers_UsesDefaults()
    {
        var care = new PetCare(double.NaN, double.PositiveInfinity);

        Assert.Equal(PetCare.DefaultSatiety, care.Satiety);
        Assert.Equal(PetCare.DefaultMood, care.Mood);
    }

    [Fact]
    public void Interactions_ChangeMood()
    {
        var care = new PetCare(80, 50);

        care.HeadPatted();
        care.Clicked();
        Assert.Equal(54, care.Mood);

        care.Annoyed();
        Assert.Equal(49, care.Mood);
    }

    [Theory]
    [InlineData((int)PetFood.RiceBall, 90, 52)]
    [InlineData((int)PetFood.Cake, 75, 60)]
    [InlineData((int)PetFood.Tea, 75, 53)]
    public void Feed_AddsFoodValues_CakeIsFavorite(int food, double satiety, double mood)
    {
        var care = new PetCare(50, 50);

        Assert.Equal(FeedResult.Ate, care.Feed((PetFood)food, Now));
        Assert.Equal(satiety, care.Satiety);
        Assert.Equal(mood, care.Mood);
    }

    [Fact]
    public void Feed_WhenFull_ChangesNothing()
    {
        var care = new PetCare(95, 50);

        Assert.Equal(FeedResult.Full, care.Feed(PetFood.Cake, Now));
        Assert.Equal(95, care.Satiety);
        Assert.Equal(50, care.Mood);
    }

    [Fact]
    public void Feed_SameFoodHasCooldown()
    {
        var care = new PetCare(10, 50);
        care.Feed(PetFood.Tea, Now);

        Assert.Equal(FeedResult.CoolingDown, care.Feed(PetFood.Tea, Now.AddSeconds(29)));
        Assert.Equal(FeedResult.Ate, care.Feed(PetFood.RiceBall, Now.AddSeconds(29)));
        Assert.False(care.IsCoolingDown(PetFood.Tea, Now.AddSeconds(30)));
    }

    [Fact]
    public void Hungry_SlowsWalking()
    {
        Assert.Equal(0.8, new PetCare(24, 70).WalkSpeedFactor);
        Assert.Equal(1, new PetCare(25, 70).WalkSpeedFactor);
    }

    [Theory]
    [InlineData(80, 70, 0.1, (int)DialogueKind.Chat)]
    [InlineData(10, 70, 0.1, (int)DialogueKind.Hungry)]
    [InlineData(10, 70, 0.9, (int)DialogueKind.Chat)]
    [InlineData(80, 20, 0.9, (int)DialogueKind.Gloomy)]
    [InlineData(80, 90, 0.9, (int)DialogueKind.Cheerful)]
    [InlineData(80, 90, 0.1, (int)DialogueKind.Chat)]
    public void ChatLine_FollowsCondition(double satiety, double mood, double roll, int expected)
    {
        Assert.Equal((DialogueKind)expected, new PetCare(satiety, mood).ChatLine(roll));
    }

    [Fact]
    public void ClickLine_IsGloomyWhenMoodIsLow()
    {
        Assert.Equal(DialogueKind.Gloomy, new PetCare(80, 29).ClickLine());
        Assert.Equal(DialogueKind.Click, new PetCare(80, 30).ClickLine());
    }
}
