using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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

    internal bool FadesEnabled
    {
        get => _fadesEnabled;
        set
        {
            _fadesEnabled = value;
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
    private PoseSprite? Pose(ImageSource? source) =>
        source == null ? null : _poses.GetValueOrDefault(source);

    private void SourceChanged(object? sender, EventArgs args)
    {
        if (ReferenceEquals(_image.Source, _lastSource))
            return;
        _lastSource = _image.Source;
        Stop();
        _decoration.Show(Pose(_image.Source)?.Decoration);
    }

    internal void Transition(params PoseStep[] steps)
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
        Stop();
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
                // Heads can be far apart even with the same ground contact. Limit overlap
                // to the middle fifth so two faces never appear at half strength together.
                const double fadeSpan = 0.6;
                double outgoing = Math.Max(0, 1 - progress / fadeSpan);
                double incoming = Math.Max(0, (progress - (1 - fadeSpan)) / fadeSpan);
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
