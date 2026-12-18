using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

// Duration is the fade into Target. Hold follows it and is part of the same clock.
internal readonly record struct PoseStep(ImageSource Target, TimeSpan Duration, TimeSpan Hold);

internal sealed class PosePresenter : IDisposable
{
    private static readonly DependencyPropertyDescriptor SourceProperty =
        DependencyPropertyDescriptor.FromProperty(Image.SourceProperty, typeof(Image));
    private readonly Image _image;
    private readonly PoseDecoration _decoration;
    private readonly Dictionary<(PoseMetrics, bool), PoseSprite> _loaded = new();
    private readonly Dictionary<ImageSource, PoseSprite> _poses = new();
    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render)
        { Interval = TimeSpan.FromMilliseconds(16) };
    private PoseStep[] _steps = [];
    private ImageSource? _initial, _initialHitSource, _initialDecoration, _dominant;
    private DrawingGroup? _before, _after, _markBefore, _markAfter;
    private int _index = -1;
    private ImageSource? _lastSource;
    private bool _fadesEnabled = true;
    private bool _discrete;
    private bool _ordinary;
    private bool _heightChange;
    private int _blendDepth;

    internal bool FadesEnabled
    {
        get => _fadesEnabled;
        set
        {
            _fadesEnabled = value;
            if (!value && _ordinary)
            {
                Finish(_steps[^1].Target);
                return;
            }
            if (!value && !_discrete && _steps.Length > 0)
            {
                _discrete = true;
                Advance(_clock.Elapsed);
            }
        }
    }

    internal PosePresenter(Window owner, Image image)
    {
        _image = image;
        _decoration = new(owner, image);
        SourceProperty.AddValueChanged(image, SourceChanged);
        _timer.Tick += Tick;
    }

    internal ImageSource Load(PoseMetrics metrics, bool mirror = false)
    {
        if (!_loaded.TryGetValue((metrics, mirror), out var sprite))
        {
            sprite = PetSpriteFactory.CreatePose(metrics, mirror);
            _loaded.Add((metrics, mirror), sprite);
            _poses.Add(sprite.Body, sprite);
        }
        return sprite.Body;
    }

    internal PoseSprite? CurrentPose => Pose(_dominant ?? _image.Source);
    // 入場台詞與選單須立即看到新動作。只有滑鼠命中依目前較清楚的圖判斷。
    internal PoseSprite? TargetPose => Pose(_steps.Length == 0 ? _image.Source : _steps[^1].Target);
    private PoseSprite? Pose(ImageSource? source) =>
        source == null ? null : _poses.GetValueOrDefault(source);

    private double HeadTop(ImageSource source) => Pose(source)?.Metrics is { } pose
        ? pose.ToCanvas(pose.Head.MinBy(point => point.Y)).Y
        : PoseMetrics.CanvasContact.Y - PoseMetrics.TargetStandingHeight;

    private void SourceChanged(object? sender, EventArgs args)
    {
        if (ReferenceEquals(_image.Source, _lastSource))
            return;
        _lastSource = _image.Source;
        Stop();
        _decoration.Show(Pose(_image.Source)?.Decoration);
    }

    internal void Show(ImageSource target, bool immediate = false)
    {
        if (immediate || !_fadesEnabled || _image.Source == null)
            Finish(target);
        else if (!ReferenceEquals(target, _steps.Length == 0 ? _image.Source : _steps[^1].Target))
            Begin([new PoseStep(target, MotionSettings.PoseFade, TimeSpan.Zero)], ordinary: true);
    }

    internal void Transition(params PoseStep[] steps) => Begin(steps, ordinary: false);

    private void Begin(PoseStep[] steps, bool ordinary)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Length == 0 || steps.Any(s => s.Target == null ||
            s.Duration <= TimeSpan.Zero || s.Hold < TimeSpan.Zero))
            throw new ArgumentException("Each transition needs a target and positive fade duration.", nameof(steps));
        // Keep the currently rendered blend when replacing a fade. The old groups stop
        // changing once Stop drops their references, so the new first frame is continuous.
        var displayed = _image.Source ?? throw new InvalidOperationException("A transition needs an initial sprite.");
        var hitSource = _dominant ?? displayed;
        var mark = _decoration.Source;
        int depth = _blendDepth;
        // 連續中斷才把舊的混合圖合成一張，避免 DrawingGroup 鏈隨連點無限增長。
        if (depth >= 3)
        {
            displayed = Snapshot(displayed);
            if (mark != null)
                mark = Snapshot(mark);
            depth = 0;
        }
        Stop();
        _blendDepth = depth + 1;
        _ordinary = ordinary;
        _heightChange = ordinary && depth == 0 &&
            Math.Abs(HeadTop(hitSource) - HeadTop(steps[0].Target)) >= MotionSettings.HeadShiftDip;
        _initial = displayed;
        _initialHitSource = hitSource;
        _initialDecoration = mark;
        _steps = steps.ToArray();
        _discrete = !_fadesEnabled;
        _timer.Interval = TimeSpan.FromMilliseconds(16);
        _clock.Restart();
        Advance(TimeSpan.Zero);
        _timer.Start();
    }

    private void Tick(object? sender, EventArgs args) => Advance(_clock.Elapsed);

    internal void Advance(TimeSpan elapsed)
    {
        if (_steps.Length == 0)
            return;
        ImageSource from = _initial!;
        for (int i = 0; i < _steps.Length; i++)
        {
            var step = _steps[i];
            if (elapsed < step.Duration + step.Hold)
            {
                double progress = Math.Clamp(elapsed / step.Duration, 0, 1);
                _dominant = progress >= 0.5 ? step.Target : i == 0 ? _initialHitSource : from;
                if (_discrete)
                {
                    // 起身仍在相同時點換成坐姿及站姿，僅排程下一個換圖或結束點。
                    Write(_dominant!);
                    _decoration.Show(Pose(_dominant)?.Decoration);
                    var boundary = progress < 0.5 ? step.Duration / 2 : step.Duration + step.Hold;
                    _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, (boundary - elapsed).TotalMilliseconds));
                    return;
                }
                if (_index != i)
                {
                    _index = i;
                    Write(Blend(from, step.Target, out _before, out _after));
                    var first = i == 0 ? _initialDecoration : Pose(from)?.Decoration;
                    var second = Pose(step.Target)?.Decoration;
                    _decoration.Show(first == null && second == null ? null :
                        Blend(first, second, out _markBefore, out _markAfter));
                }
                double outgoing = OpacityAt(progress);
                double incoming = OpacityAt(1 - progress);
                _before!.Opacity = outgoing;
                _after!.Opacity = incoming;
                if (_markBefore != null) _markBefore.Opacity = outgoing;
                if (_markAfter != null) _markAfter.Opacity = incoming;
                return;
            }
            elapsed -= step.Duration + step.Hold;
            from = step.Target;
        }
        Finish(from);
    }

    private double OpacityAt(double elapsed)
    {
        // 保留起身原有的線性短重疊；一般切態只在頭部高度落差大時縮短重疊。
        // 連切時舊畫面可能已在淡出，維持亮度以免反覆變暗。
        if (!_ordinary)
            return Math.Max(0, 1 - elapsed / 0.6);
        double t = _heightChange ? elapsed / MotionSettings.LowPoseFadeSpan : elapsed;
        return Math.Max(0, 1 - t * t);
    }

    private static ImageSource Snapshot(ImageSource source)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
            context.DrawImage(source, new Rect(0, 0, 280, 280));
        var bitmap = new RenderTargetBitmap(560, 560, 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static ImageSource Blend(ImageSource? first, ImageSource? second,
        out DrawingGroup before, out DrawingGroup after)
    {
        static DrawingGroup Layer(ImageSource? source)
        {
            var group = new DrawingGroup();
            if (source != null)
                group.Children.Add(new ImageDrawing(source, new Rect(0, 0, 280, 280)));
            return group;
        }
        before = Layer(first);
        after = Layer(second);
        var layers = new DrawingGroup();
        layers.Children.Add(before);
        layers.Children.Add(after);
        return new DrawingImage(layers);
    }

    private void Write(ImageSource source)
    {
        _lastSource = source;
        _image.Source = source;
    }

    private void Finish(ImageSource source)
    {
        Stop();
        Write(source);
        _decoration.Show(Pose(source)?.Decoration);
    }

    internal void Cancel()
    {
        if (_dominant != null)
            Finish(_dominant);
    }

    private void Stop()
    {
        _timer.Stop();
        _clock.Reset();
        _steps = [];
        _ordinary = false;
        _blendDepth = 0;
        _initial = _initialHitSource = _initialDecoration = _dominant = null;
        _before = _after = _markBefore = _markAfter = null;
        _index = -1;
    }

    public void Dispose()
    {
        Stop();
        SourceProperty.RemoveValueChanged(_image, SourceChanged);
        _timer.Tick -= Tick;
        _decoration.Dispose();
    }
}
