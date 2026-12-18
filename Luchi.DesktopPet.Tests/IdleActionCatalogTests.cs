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
                }, true, TimeSpan.FromMinutes(1), true, true));
            Assert.Equal(eligible, picks.Order());
        }
    }

    [Theory]
    [InlineData(false, 6000, true, true, 4)]
    [InlineData(true, 3999, true, true, 4)]
    [InlineData(true, 4000, true, true, 5)]
    [InlineData(true, 5999, true, true, 5)]
    [InlineData(true, 6000, false, true, 5)]
    [InlineData(true, 6000, true, true, 6)]
    public void RestPoolPreservesOriginalIndices(bool grounded, int remaining, bool sit, bool prone, int count)
    {
        var picks = Enumerable.Range(0, count).Select(draw => IdleActionCatalog.Pick(null, limit =>
        {
            Assert.Equal(count, limit);
            return draw;
        }, grounded, TimeSpan.FromMilliseconds(remaining), sit, prone)).ToArray();
        Assert.Equal(count, picks.Distinct().Count());
        Assert.Equal(grounded && sit && remaining >= 4000, picks.Contains(4));
        Assert.Equal(grounded && prone && remaining >= 6000, picks.Contains(5));
        foreach (int last in Enumerable.Range(0, 6))
            for (int draw = 0; draw < count - (picks.Contains(last) ? 1 : 0); draw++)
                Assert.NotEqual(last, IdleActionCatalog.Pick(last, _ => draw, grounded,
                    TimeSpan.FromMilliseconds(remaining), sit, prone));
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
