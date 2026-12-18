namespace Luchi.DesktopPet.Tests;

public sealed class IdleActionCatalogTests
{
    [Fact]
    public void Pick_ReachesEveryEligibleActionIncludingThinking()
    {
        int count = IdleActionCatalog.Actions.Count;
        var all = Enumerable.Range(0, count).ToArray();
        Assert.Single(all, i => IdleActionCatalog.Actions[i].Any(frame => frame.Sprite == "thinking"));

        foreach (int? last in all.Cast<int?>().Prepend(null))
        {
            var eligible = all.Where(index => index != last).ToArray();
            var picks = Enumerable.Range(0, eligible.Length).Select(draw =>
                IdleActionCatalog.Pick(last, limit =>
                {
                    Assert.Equal(eligible.Length, limit);
                    return draw;
                }));
            Assert.Equal(eligible, picks.Order());
        }
    }

    [Theory]
    [InlineData(0, 2000)]
    [InlineData(500, 2500)]
    [InlineData(1000, 3000)]
    public void Thinking_HoldsOneFrameForTwoToThreeSeconds(int draw, int expectedMs)
    {
        var thinking = IdleActionCatalog.Actions.Single(action => action.Any(frame => frame.Sprite == "thinking"));
        var frame = Assert.Single(thinking);
        Assert.Equal(expectedMs, frame.HoldMilliseconds(limit =>
        {
            Assert.Equal(1001, limit);
            return draw;
        }));
    }
}
