using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ShapePath = System.Windows.Shapes.Path;

namespace Luchi.DesktopPet;

// 共用 PoseDecoration 的穿透視窗。只在有粒子或原圖裝飾時建立，動畫由 WPF 時鐘驅動。
internal sealed class ParticleLayer : Canvas
{
    private readonly Image _mark = new() { Width = 280, Height = 280 };
    private readonly TranslateTransform _float = new();
    private readonly Action _completed;
    private Storyboard? _burst;
    private bool _floating;

    internal ParticleLayer(Action completed)
    {
        _completed = completed;
        Width = Height = 280;
        IsHitTestVisible = false;
        _mark.RenderTransform = _float;
        Children.Add(_mark);
    }

    internal ImageSource? Mark => _mark.Source;
    internal int Count => Children.Count - 1;

    internal void SetMark(ImageSource? source, bool animate)
    {
        if (Mark == source && _floating == animate)
            return;
        _mark.Source = source;
        _float.BeginAnimation(TranslateTransform.YProperty, null);
        _mark.BeginAnimation(OpacityProperty, null);
        _floating = animate && source != null;
        if (!_floating)
            return;

        var duration = TimeSpan.FromMilliseconds(MotionSettings.SleepDriftMs);
        var rise = new DoubleAnimation(0, -MotionSettings.SleepRise, duration)
            { RepeatBehavior = RepeatBehavior.Forever };
        var opacity = Pulse(duration);
        opacity.RepeatBehavior = RepeatBehavior.Forever;
        Timeline.SetDesiredFrameRate(rise, MotionSettings.BreathFramesPerSecond);
        Timeline.SetDesiredFrameRate(opacity, MotionSettings.BreathFramesPerSecond);
        _float.BeginAnimation(TranslateTransform.YProperty, rise);
        _mark.BeginAnimation(OpacityProperty, opacity);
    }

    private static DoubleAnimationUsingKeyFrames Pulse(TimeSpan duration) => new()
    {
        Duration = duration,
        KeyFrames =
        {
            new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)),
            new LinearDoubleKeyFrame(1, KeyTime.FromPercent(0.24)),
            new LinearDoubleKeyFrame(0.88, KeyTime.FromPercent(0.62)),
            new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1))
        }
    };

    internal void Play(ParticleKind kind)
    {
        if (_burst != null)
        {
            _burst.Remove(this);
            _burst = null;
            Children.RemoveRange(1, Count);
        }
        var specs = ParticlePlan.Get(kind);
        if (specs.Count == 0)
            return;

        var storyboard = new Storyboard();
        Timeline.SetDesiredFrameRate(storyboard, MotionSettings.ParticleFramesPerSecond);
        foreach (var spec in specs.Take(MotionSettings.MaxParticles - MotionSettings.MaxSleepMarks))
            AddParticle(storyboard, spec, kind);

        if (kind == ParticleKind.Stars)
            storyboard.RepeatBehavior = RepeatBehavior.Forever;
        else
            storyboard.Completed += (_, _) =>
            {
                if (storyboard != _burst)
                    return;
                Play(ParticleKind.None);
                _completed();
            };
        _burst = storyboard;
        storyboard.Begin(this, true);
    }

    private void AddParticle(Storyboard storyboard, ParticleSpec spec, ParticleKind kind)
    {
        var offset = new TranslateTransform();
        var transforms = new TransformGroup();
        transforms.Children.Add(new ScaleTransform(spec.Size, spec.Size, 8, 8));
        transforms.Children.Add(offset);
        var particle = Shape(kind);
        particle.RenderTransform = transforms;
        particle.Opacity = 0;
        SetLeft(particle, spec.X - 8);
        SetTop(particle, spec.Y - 8);
        Children.Add(particle);

        var duration = TimeSpan.FromMilliseconds(spec.DurationMs);
        void Animate(DependencyObject target, DependencyProperty property, AnimationTimeline animation)
        {
            animation.BeginTime = TimeSpan.FromMilliseconds(spec.DelayMs);
            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, new PropertyPath(property));
            storyboard.Children.Add(animation);
        }

        Animate(particle, OpacityProperty, Pulse(duration));
        if (spec.Rise != 0)
            Animate(offset, TranslateTransform.YProperty, new DoubleAnimation(0, -spec.Rise, duration));
        if (spec.Drift != 0)
            Animate(offset, TranslateTransform.XProperty, new DoubleAnimation(0, spec.Drift, duration)
                { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
    }

    private static Geometry FrozenShape(string path)
    {
        var geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }

    private static readonly Geometry Heart = FrozenShape(
        "M8,15 C6,13 0,9 0,5 C0,0 6,-1 8,4 C10,-1 16,0 16,5 C16,9 10,13 8,15Z");
    private static readonly Geometry Wisp = FrozenShape("M8,15 C14,10 2,7 8,1");
    private static readonly Geometry Star = FrozenShape("M8,0 Q9,7 16,8 Q9,9 8,16 Q7,9 0,8 Q7,7 8,0Z");

    private static ShapePath Shape(ParticleKind kind) => kind switch
    {
        ParticleKind.Hearts => new ShapePath
        {
            Data = Heart,
            Fill = new SolidColorBrush(Color.FromRgb(255, 136, 163)),
            Stroke = Brushes.LavenderBlush, StrokeThickness = 1.2
        },
        ParticleKind.Steam => new ShapePath
        {
            Data = Wisp,
            Stroke = Brushes.FloralWhite, StrokeThickness = 2.2,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        },
        _ => new ShapePath
        {
            Data = Star,
            Fill = Brushes.LightYellow, Stroke = Brushes.Goldenrod, StrokeThickness = 0.9
        }
    };
}
