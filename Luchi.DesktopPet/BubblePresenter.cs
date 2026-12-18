using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Luchi.DesktopPet;

// 氣泡只處理呈現。關閉動畫或換句時，不改動互動、夢話或閒聊計時器。
internal sealed class BubblePresenter
{
    private readonly Border _bubble;
    private readonly TextBlock _text;
    private readonly ScaleTransform _scale = new();
    private AnimationClock? _fade;

    internal BubblePresenter(Border bubble, TextBlock text)
    {
        _bubble = bubble;
        _text = text;
        _bubble.RenderTransform = _scale;
    }

    internal void Show(string text, bool animate)
    {
        CancelFade();
        ResetScale();
        _text.Text = text;
        _bubble.Visibility = Visibility.Visible;
        if (!animate)
            return;

        var pop = new DoubleAnimationUsingKeyFrames
        {
            FillBehavior = FillBehavior.Stop,
            KeyFrames =
            {
                new LinearDoubleKeyFrame(MotionSettings.BubbleStart, KeyTime.FromTimeSpan(TimeSpan.Zero)),
                new EasingDoubleKeyFrame(MotionSettings.BubblePeak, KeyTime.FromTimeSpan(MotionSettings.BubbleRise),
                    new QuadraticEase { EasingMode = EasingMode.EaseOut }),
                new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(MotionSettings.BubbleSettle),
                    new SineEase { EasingMode = EasingMode.EaseInOut })
            }
        };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
    }

    internal void Hide(bool animate)
    {
        if (!animate)
        {
            _bubble.Visibility = Visibility.Hidden;
            CancelFade();
            ResetScale();
            return;
        }
        if (_bubble.Visibility != Visibility.Visible || _fade != null)
            return;

        _fade = new DoubleAnimation(1, 0, MotionSettings.BubbleFade).CreateClock();
        _fade.Completed += FadeCompleted;
        _bubble.ApplyAnimationClock(UIElement.OpacityProperty, _fade);
    }

    private void FadeCompleted(object? sender, EventArgs args)
    {
        // 只允許目前的淡出時鐘隱藏氣泡，避免舊句蓋掉剛出現的餵食等回饋。
        if (ReferenceEquals(sender, _fade))
            FinishHiding();
    }

    internal void FinishHiding()
    {
        if (_fade != null)
            Hide(animate: false);
    }

    internal void Settle()
    {
        if (_fade != null)
            FinishHiding();
        else
            ResetScale();
    }

    private void CancelFade()
    {
        if (_fade == null)
            return;
        _fade.Completed -= FadeCompleted;
        _fade = null;
        _bubble.ApplyAnimationClock(UIElement.OpacityProperty, null);
    }

    private void ResetScale()
    {
        if (!_scale.HasAnimatedProperties)
            return;
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
    }
}
