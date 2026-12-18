using System.Windows.Media;
using System.Windows.Media.Animation;
using static Luchi.DesktopPet.MotionSettings;

namespace Luchi.DesktopPet;

// 只跟著走路換格或轉身起點播放。腳底固定，動畫結束不驅動換格、位移或停頓。
internal static class WalkMotion
{
    internal static readonly DoubleAnimationUsingKeyFrames Footfall = Pulse(
        (StepDownMs, 1 - StepCompression), (StepUpMs, 1 + StepRebound), (StepEndMs, 1));
    internal static readonly DoubleAnimationUsingKeyFrames Pivot = Pulse(
        (TurnInMs, 1 - TurnCompression), (TurnEndMs, 1));

    private static DoubleAnimationUsingKeyFrames Pulse(params (int Ms, double Scale)[] keys)
    {
        var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.Zero));
        foreach (var (ms, scale) in keys)
        {
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(scale, TimeSpan.FromMilliseconds(ms),
                new SineEase { EasingMode = EasingMode.EaseInOut }));
        }
        animation.Freeze();
        return animation;
    }

    internal static void Step(ScaleTransform scale, int frame, bool enabled)
    {
        // 兩個方向的第 1、4 格分別是左右腳著地。
        if (enabled && frame is 0 or 3)
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Footfall);
    }

    internal static void Turn(ScaleTransform scale, bool enabled)
    {
        if (enabled)
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Pivot);
    }

    internal static void Reset(ScaleTransform scale)
    {
        if (!scale.HasAnimatedProperties)
            return;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
    }
}
