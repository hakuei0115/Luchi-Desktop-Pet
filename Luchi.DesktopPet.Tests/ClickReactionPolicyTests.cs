namespace Luchi.DesktopPet.Tests;

public class ClickReactionPolicyTests
{
    private static ClickReactionPolicy Create() =>
        new(threshold: 5, window: TimeSpan.FromSeconds(3));

    private static ClickReaction Click(
        ClickReactionPolicy policy,
        long ms,
        bool sleeping = false,
        bool angry = false) =>
        policy.Decide(sleeping, angry, ms);

    [Fact]
    public void FewClicks_AreNormalClicks()
    {
        var policy = Create();

        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(ClickReaction.Click, Click(policy, i * 300));
        }
    }

    [Fact]
    public void FifthClickWithinWindow_GetsAngry()
    {
        var policy = Create();

        for (int i = 0; i < 4; i++)
        {
            Click(policy, i * 300);
        }

        Assert.Equal(ClickReaction.Angry, Click(policy, 1200));
    }

    [Fact]
    public void ClicksSpreadBeyondWindow_NeverGetAngry()
    {
        var policy = Create();

        for (int i = 0; i < 20; i++)
        {
            // 每 1 秒點一次：任何 3 秒窗口內最多 4 次。
            Assert.Equal(ClickReaction.Click, Click(policy, i * 1000));
        }
    }

    [Fact]
    public void WindowBoundary_ExactlyThreeSecondsStillCounts()
    {
        var policy = Create();

        Click(policy, 0);
        Click(policy, 750);
        Click(policy, 1500);
        Click(policy, 2250);

        // 與第一次點擊剛好相隔 3000 ms，仍在窗口內。
        Assert.Equal(ClickReaction.Angry, Click(policy, 3000));
    }

    [Fact]
    public void WindowBoundary_JustOverThreeSecondsDropsOldestClick()
    {
        var policy = Create();

        Click(policy, 0);
        Click(policy, 750);
        Click(policy, 1500);
        Click(policy, 2250);

        Assert.Equal(ClickReaction.Click, Click(policy, 3001));
    }

    [Fact]
    public void AfterAngry_CounterRestarts()
    {
        var policy = Create();

        for (int i = 0; i < 5; i++)
        {
            Click(policy, i * 100);
        }

        // 生氣結束後重新累計，不會下一次點擊就又生氣。
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(ClickReaction.Click, Click(policy, 10_000 + i * 100));
        }

        Assert.Equal(ClickReaction.Angry, Click(policy, 10_400));
    }

    [Fact]
    public void WhileAngry_ClicksKeepHerAngryAndAreNotCounted()
    {
        var policy = Create();

        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(
                ClickReaction.Angry,
                Click(policy, i * 100, angry: true));
        }

        // 生氣期間的點擊沒有進入計數，之後仍需要完整 5 次。
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(ClickReaction.Click, Click(policy, 1000 + i * 100));
        }
    }

    [Fact]
    public void ClickingASleepingPet_WakesHerUp()
    {
        Assert.Equal(
            ClickReaction.WakeUp,
            Click(Create(), 0, sleeping: true));
    }

    [Fact]
    public void WakingUp_ClearsEarlierClicks()
    {
        var policy = Create();

        for (int i = 0; i < 4; i++)
        {
            Click(policy, i * 100);
        }

        Assert.Equal(ClickReaction.WakeUp, Click(policy, 500, sleeping: true));

        // 叫醒前的 4 次點擊已清空，接下來的第一次只是普通點擊。
        Assert.Equal(ClickReaction.Click, Click(policy, 600));
    }

    [Fact]
    public void SleepingTakesPriorityOverAngry() =>
        Assert.Equal(
            ClickReaction.WakeUp,
            Click(Create(), 0, sleeping: true, angry: true));

    [Fact]
    public void Reset_ClearsRecentClicks()
    {
        var policy = Create();

        for (int i = 0; i < 4; i++)
        {
            Click(policy, i * 100);
        }

        policy.Reset();

        Assert.Equal(ClickReaction.Click, Click(policy, 500));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(5, 0)]
    [InlineData(5, -1)]
    public void Constructor_RejectsInvalidArguments(int threshold, double seconds)
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            new ClickReactionPolicy(threshold, TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void ThresholdOfOne_AlwaysAngry()
    {
        var policy = new ClickReactionPolicy(1, TimeSpan.FromSeconds(3));

        Assert.Equal(ClickReaction.Angry, Click(policy, 0));
    }
}
