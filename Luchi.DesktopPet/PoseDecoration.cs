using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Luchi.DesktopPet;

// A visible opaque mark on the pet HWND would take mouse input even if WPF ignored it.
// Only the mark gets its own owned, layered, input-transparent HWND. The pet keeps capture.
internal sealed class PoseDecoration(Window owner, Image pet) : IDisposable
{
    private HwndSource? _layer;
    private Image? _image;
    private Int32Rect _lastBounds;
    internal ImageSource? Source => _image?.Source;

    internal void Show(ImageSource? source)
    {
        if (source == null || !pet.IsVisible)
        {
            Dispose();
            return;
        }
        if (_layer == null)
        {
            const int popup = unchecked((int)0x80000000);
            const int transparent = 0x20, toolWindow = 0x80, noActivate = 0x08000000;
            _layer = new HwndSource(new HwndSourceParameters("Luchi pose decoration")
            {
                ParentWindow = new WindowInteropHelper(owner).Handle,
                WindowStyle = popup, ExtendedWindowStyle = transparent | toolWindow | noActivate,
                UsesPerPixelOpacity = true, Width = 1, Height = 1
            });
            _image = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false };
            _layer.RootVisual = _image;
            _layer.SizeToContent = SizeToContent.Manual;
            owner.LocationChanged += Position;
            pet.LayoutUpdated += Position;
            pet.RenderTransform.Changed += Position;
            owner.DpiChanged += DpiChanged;
        }
        _image!.Source = source;
        Position(null, EventArgs.Empty);
    }

    private void Position(object? sender, EventArgs args)
    {
        if (_layer == null || !pet.IsVisible || PresentationSource.FromVisual(pet) == null)
        {
            Dispose();
            return;
        }
        // PointToScreen includes layout sizing, per-monitor DPI and the landing transform.
        var a = pet.PointToScreen(new Point());
        var b = pet.PointToScreen(new Point(pet.ActualWidth, pet.ActualHeight));
        var bounds = new Int32Rect((int)Math.Round(Math.Min(a.X, b.X)), (int)Math.Round(Math.Min(a.Y, b.Y)),
            Math.Max(1, (int)Math.Round(Math.Abs(b.X - a.X))), Math.Max(1, (int)Math.Round(Math.Abs(b.Y - a.Y))));
        if (bounds == _lastBounds)
            return;
        const uint noActivate = 0x10, showWindow = 0x40, noZOrder = 0x4;
        if (SetWindowPos(_layer.Handle, 0, bounds.X, bounds.Y, bounds.Width, bounds.Height,
            noActivate | showWindow | noZOrder))
            _lastBounds = bounds;
    }

    private void DpiChanged(object sender, DpiChangedEventArgs args) => Position(sender, args);

    public void Dispose()
    {
        if (_layer == null)
            return;
        owner.LocationChanged -= Position;
        pet.LayoutUpdated -= Position;
        pet.RenderTransform.Changed -= Position;
        owner.DpiChanged -= DpiChanged;
        _layer.Dispose();
        _layer = null;
        _image = null;
        _lastBounds = default;
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y,
        int width, int height, uint flags);
}
