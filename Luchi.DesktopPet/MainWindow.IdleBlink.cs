using System;
using System.Windows.Media;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private const int IdleBlinkIntervalMs = 4000;

    private readonly DispatcherTimer _idleBlinkTimer = new();
    private (ImageSource Image, int HoldMilliseconds)[] _idleBlinkFrames = [];
    private int _nextIdleBlinkFrame;

    private ImageSource InitializeIdleBlink()
    {
        _idleBlinkFrames =
        [
            (LoadIdleBlinkFrame("open-1"), 35),
            (LoadIdleBlinkFrame("half-1"), 45),
            (LoadIdleBlinkFrame("closed"), 60),
            (LoadIdleBlinkFrame("half-2"), 45),
            (LoadIdleBlinkFrame("open-2"), IdleBlinkIntervalMs)
        ];

        _idleBlinkTimer.Tick += IdleBlinkTimer_Tick;
        Closed += (_, _) => _idleBlinkTimer.Stop();

        return _idleBlinkFrames[^1].Image;
    }

    private static ImageSource LoadIdleBlinkFrame(string frameName)
    {
        return PetSpriteFactory.Create(
            $"Assets/luchi-idle-{frameName}.png",
            1186,
            1327,
            PoseMetrics.StandingHeadTop,
            PoseMetrics.StandingFoot);
    }

    // 只在 Idle 狀態呼叫：從睜眼畫面重新計時。
    private void StartIdleBlink()
    {
        PauseIdleBlink();

        _idleBlinkTimer.Interval = TimeSpan.FromMilliseconds(IdleBlinkIntervalMs);
        _idleBlinkTimer.Start();
    }

    private void PauseIdleBlink(bool restoreImage = true)
    {
        _idleBlinkTimer.Stop();

        if (_nextIdleBlinkFrame != 0)
        {
            _nextIdleBlinkFrame = 0;
            if (restoreImage)
                PetImage.Source = _idleSprite;
        }
    }

    private void IdleBlinkTimer_Tick(object? sender, EventArgs e)
    {
        if (_state != PetState.Idle)
        {
            _idleBlinkTimer.Stop();
            return;
        }

        var frame = _idleBlinkFrames[_nextIdleBlinkFrame];
        PetImage.Source = frame.Image;
        _idleBlinkTimer.Interval = TimeSpan.FromMilliseconds(frame.HoldMilliseconds);
        _nextIdleBlinkFrame = (_nextIdleBlinkFrame + 1) % _idleBlinkFrames.Length;
    }
}
