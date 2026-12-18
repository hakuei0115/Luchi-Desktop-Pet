using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private readonly DispatcherTimer _swingTimer = new(DispatcherPriority.Render)
        { Interval = TimeSpan.FromMilliseconds(16) };
    private HwndSource? _swingSource;
    private DragSwing? _swing;
    private bool _returningSwing;
    private double _releaseAngle;
    private long _releasedAt;

    private void SyncSwing()
    {
        if (!EffectsActive || !_settings.DraggedPoseEnabled)
        {
            StopSwing();
            return;
        }
        if (_state == PetState.Dragging && _swingSource == null)
        {
            var handle = new WindowInteropHelper(this).Handle;
            _swingSource = HwndSource.FromHwnd(handle);
            if (_swingSource == null)
                return;
            _swing = new DragSwing();
            PetRotation.CenterX = PoseMetrics.DragPivot.X;
            PetRotation.CenterY = PoseMetrics.DragPivot.Y;
            _swingSource.AddHook(ObserveMove);
        }
        else if (_state != PetState.Dragging && _swingSource != null)
        {
            // 此時 DragEnded 已決定地面或半空，落下計時也已啟動。回正不阻塞狀態切換。
            double angle = PetRotation.Angle;
            StopSwing();
            if (angle == 0 || _state is not (PetState.Idle or PetState.Falling))
                return;
            if (_state == PetState.Idle)
            {
                PetRotation.CenterX = PoseMetrics.CanvasContact.X;
                PetRotation.CenterY = PoseMetrics.CanvasContact.Y;
            }
            PetRotation.Angle = _releaseAngle = angle;
            _releasedAt = Environment.TickCount64;
            _returningSwing = true;
            _swingTimer.Start();
        }
    }

    // DragMove 進入原生移動迴圈後沒有一般 MouseMove。直接用 WM_MOVING 的
    // 建議視窗左緣取位移，不攔截訊息、不改 RECT，也不讀取或保存游標軌跡。
    private nint ObserveMove(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int wmMoving = 0x0216;
        if (message == wmMoving && lParam != 0 && _swing != null && _state == PetState.Dragging)
        {
            _swing.Move(Marshal.ReadInt32(lParam), VisualTreeHelper.GetDpi(this).DpiScaleX,
                Environment.TickCount64);
            PetRotation.Angle = _swing.Angle;
            if (_swing.Moving)
                _swingTimer.Start();
        }
        return 0;
    }

    private void SwingTick(object? sender, EventArgs e)
    {
        long now = Environment.TickCount64;
        if (_returningSwing)
        {
            PetRotation.Angle = DragSwing.Returning(_releaseAngle, now - _releasedAt);
            if (now - _releasedAt >= MotionSettings.SwingReleaseMs)
            {
                StopSwing();
                RefreshBreathing();
            }
        }
        else if (_swing != null)
        {
            _swing.Coast(now);
            PetRotation.Angle = _swing.Moving ? _swing.Angle : 0;
            if (!_swing.Moving)
                _swingTimer.Stop();
        }
    }

    private void StopSwing()
    {
        _swingTimer.Stop();
        _swingSource?.RemoveHook(ObserveMove);
        _swingSource = null;
        _swing = null;
        _returningSwing = false;
        PetRotation.Angle = 0;
    }
}
