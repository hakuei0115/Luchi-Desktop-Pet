namespace Luchi.DesktopPet.Tests;

public sealed class PetTouchTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(60, true)]
    [InlineData(131, true)]
    [InlineData(132, false)]
    [InlineData(200, false)]
    [InlineData(279, false)]
    public void Classify_Uses47PercentOfHeightAsTheHead(double y, bool isHead) =>
        Assert.Equal(
            isHead ? TouchZone.Head : TouchZone.Body,
            PetTouch.Classify(y, 280));

    [Fact]
    public void Classify_IsIndependentOfScale()
    {
        // 同一個相對位置，圖片放大後結果不變。
        Assert.Equal(PetTouch.Classify(100, 280), PetTouch.Classify(200, 560));
        Assert.Equal(PetTouch.Classify(150, 280), PetTouch.Classify(300, 560));
    }

    [Fact]
    public void Classify_ZeroHeight_IsBody() =>
        Assert.Equal(TouchZone.Body, PetTouch.Classify(0, 0));
}
