using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private const int WalkFrameIntervalMs = 120;
    private const double WalkCharacterHeight = 1330;
    private const double WalkAnchorX = 515;

    // 腳底（最低不透明像素）的 Y 座標，依 walk-1 ~ walk-5 順序。
    private static readonly int[] WalkFootY = [1388, 1362, 1342, 1368, 1356];

    private readonly DispatcherTimer _walkTimer = new();
    private ImageSource[] _walkFrames = [];
    private int _nextWalkFrame;
    private bool _isWalking;

    private void InitializeWalkAnimation()
    {
        _walkFrames = new ImageSource[WalkFootY.Length];
        for (int i = 0; i < WalkFootY.Length; i++)
        {
            // 所有影格使用相同的角色高度，避免縮放不一致造成跳動。
            _walkFrames[i] = PetSpriteFactory.Create(
                $"Assets/luchi-walk-{i + 1}.png",
                1086,
                1448,
                WalkFootY[i] - WalkCharacterHeight,
                new Point(WalkAnchorX, WalkFootY[i]));
        }

        _walkTimer.Interval = TimeSpan.FromMilliseconds(WalkFrameIntervalMs);
        _walkTimer.Tick += (_, _) => ShowNextWalkFrame();
    }

    private void StartWalkAnimation()
    {
        PauseIdleBlink();
        _isWalking = true;
        _nextWalkFrame = 0;
        ShowNextWalkFrame();
        _walkTimer.Start();
    }

    private void StopWalkAnimation()
    {
        _walkTimer.Stop();

        if (_isWalking)
        {
            _isWalking = false;
            PetImage.Source = _idleSprite;
        }
    }

    private void ShowNextWalkFrame()
    {
        PetImage.Source = _walkFrames[_nextWalkFrame];
        _nextWalkFrame = (_nextWalkFrame + 1) % _walkFrames.Length;
    }
}
