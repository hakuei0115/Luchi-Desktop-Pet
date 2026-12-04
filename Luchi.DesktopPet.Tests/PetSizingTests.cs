namespace Luchi.DesktopPet.Tests;

public sealed class PetSizingTests
{
    // 筆電 1920x1200 加 150%：工作區約 760 DIP（扣掉工作列）。
    private const double LaptopWorkHeight = 760;

    // 3840x2160 加 150%：工作區約 1400 DIP。
    private const double MonitorWorkHeight = 1400;

    [Fact]
    public void Normal_IsTheCurrentSize()
    {
        Assert.Equal(1.0, PetSizing.Factor(PetSize.Normal));
        Assert.Equal(300, PetSizing.BaseWindowWidth);
        Assert.Equal(380, PetSizing.BaseWindowHeight);
    }

    [Fact]
    public void Factors_IncreaseWithEachStep()
    {
        double previous = 0;

        foreach (PetSize size in Enum.GetValues<PetSize>())
        {
            double factor = PetSizing.Factor(size);
            Assert.True(factor > previous);
            previous = factor;
        }
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Laptop_HidesSizesThatDoNotFit(int size, bool expected) =>
        Assert.Equal(
            expected,
            PetSizing.IsAvailable((PetSize)size, LaptopWorkHeight));

    [Fact]
    public void LargeMonitor_OffersEverySize()
    {
        foreach (PetSize size in Enum.GetValues<PetSize>())
        {
            Assert.True(PetSizing.IsAvailable(size, MonitorWorkHeight));
        }
    }

    [Fact]
    public void FitRule_UsesAtMostEightyPercentOfWorkAreaHeight()
    {
        // Normal 的視窗高 380，剛好 475 的 80% 是 380。
        Assert.True(PetSizing.Fits(PetSize.Normal, 475));
        Assert.False(PetSizing.Fits(PetSize.Normal, 474));
    }

    [Fact]
    public void Smallest_IsAlwaysAvailable()
    {
        Assert.True(PetSizing.IsAvailable(PetSize.Small, 10));
        Assert.False(PetSizing.IsAvailable(PetSize.Normal, 10));
    }

    [Fact]
    public void Resolve_KeepsTheWantedSizeWhenItFits()
    {
        Assert.Equal(
            PetSize.XLarge,
            PetSizing.Resolve(PetSize.XLarge, LaptopWorkHeight));
    }

    [Fact]
    public void Resolve_FallsBackToTheLargestThatFits()
    {
        // 在家設了超大，帶到筆電上：退到特大。
        Assert.Equal(
            PetSize.XLarge,
            PetSizing.Resolve(PetSize.Huge, LaptopWorkHeight));

        Assert.Equal(PetSize.Large, PetSizing.Resolve(PetSize.Huge, 600));
    }

    [Fact]
    public void Resolve_NeverGoesBelowSmall() =>
        Assert.Equal(PetSize.Small, PetSizing.Resolve(PetSize.Huge, 10));
}
