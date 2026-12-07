namespace Luchi.DesktopPet.Tests;

public sealed class NoRepeatTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Pick_WithOneOrNoOptions_ReturnsZero(int count) =>
        Assert.Equal(0, NoRepeat.Pick(count, last: 0, next: n => 5));

    [Fact]
    public void Pick_FirstTime_UsesTheDrawnIndex()
    {
        Assert.Equal(2, NoRepeat.Pick(4, last: null, next: n => 2));
    }

    [Fact]
    public void Pick_FirstTime_ClampsOutOfRangeDraws()
    {
        Assert.Equal(3, NoRepeat.Pick(4, null, n => 99));
        Assert.Equal(0, NoRepeat.Pick(4, null, n => -5));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(5, 4)]
    public void Pick_NeverReturnsTheLastIndex_WhateverTheDraw(int count, int last)
    {
        for (int draw = -1; draw <= count + 1; draw++)
        {
            int d = draw;
            Assert.NotEqual(last, NoRepeat.Pick(count, last, n => d));
        }
    }

    [Fact]
    public void Pick_StaysInRange_AndCanReachEveryOtherOption()
    {
        const int count = 4;
        const int last = 2;
        var seen = new HashSet<int>();

        for (int draw = 0; draw < count - 1; draw++)
        {
            int d = draw;
            int result = NoRepeat.Pick(count, last, n => d);
            Assert.InRange(result, 0, count - 1);
            seen.Add(result);
        }

        Assert.Equal(new HashSet<int> { 0, 1, 3 }, seen);
    }

    [Fact]
    public void Pick_AsksForOneFewerOptionWhenThereIsAPreviousChoice()
    {
        int asked = 0;

        NoRepeat.Pick(5, last: 1, next: n => { asked = n; return 0; });

        Assert.Equal(4, asked);
    }

    [Fact]
    public void Pick_InvalidLast_IsTreatedAsNoPreviousChoice()
    {
        Assert.Equal(1, NoRepeat.Pick(3, last: 7, next: n => 1));
        Assert.Equal(1, NoRepeat.Pick(3, last: -1, next: n => 1));
    }
}
