using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Luchi.DesktopPet.Tests.WpfTest;

namespace Luchi.DesktopPet.Tests;

public sealed class BubblePresenterTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReplacementCancelsAnOldFadeAndSurvivesMute(bool animated) => OnSta(() =>
    {
        var bubble = new Border { Visibility = Visibility.Hidden };
        var text = new TextBlock();
        var presenter = new BubblePresenter(bubble, text);
        presenter.Show("old", true);
        presenter.Hide(true);
        Assert.True(bubble.HasAnimatedProperties);
        presenter.Show("feeding", animated);
        presenter.FinishHiding();
        Assert.Equal(Visibility.Visible, bubble.Visibility);
        Assert.Equal("feeding", text.Text);
        Assert.False(bubble.HasAnimatedProperties);
        Assert.Equal(1, bubble.Opacity);
        Assert.Equal(animated, bubble.RenderTransform.HasAnimatedProperties);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DisablingEffectsSettlesToTheRequestedVisibility(bool hiding) => OnSta(() =>
    {
        var bubble = new Border();
        var presenter = new BubblePresenter(bubble, new TextBlock());
        presenter.Show("hello", true);
        if (hiding)
        {
            presenter.Hide(true);
            presenter.Hide(true);
        }
        presenter.Settle();
        Assert.Equal(hiding ? Visibility.Hidden : Visibility.Visible, bubble.Visibility);
        Assert.False(bubble.HasAnimatedProperties);
        var scale = Assert.IsType<ScaleTransform>(bubble.RenderTransform);
        Assert.False(scale.HasAnimatedProperties);
        Assert.Equal(Matrix.Identity, scale.Value);
    });

    [Fact]
    public void MutingWhilePoppingHidesImmediatelyAndLeavesNoAnimation() => OnSta(() =>
    {
        var bubble = new Border();
        var presenter = new BubblePresenter(bubble, new TextBlock());
        presenter.Show("hello", true);
        presenter.Hide(false);
        Assert.Equal(Visibility.Hidden, bubble.Visibility);
        Assert.False(bubble.RenderTransform.HasAnimatedProperties);
        Assert.False(bubble.HasAnimatedProperties);
        presenter.Show("next", false);
        Assert.Equal(Visibility.Visible, bubble.Visibility);
        Assert.Equal(Matrix.Identity, bubble.RenderTransform.Value);
    });
}
