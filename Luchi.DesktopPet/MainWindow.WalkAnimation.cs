using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private const int WalkFrameIntervalMs = 120;
    private const double WalkCharacterHeight = 1330;
    private const double WalkAnchorX = 515;
    private const double WalkMirrorAxisX = 140;

    // 腳底（最低不透明像素）的 Y 座標，依 walk-1 ~ walk-5 順序。
    private static readonly int[] WalkFootY = [1388, 1362, 1342, 1368, 1356];

    private readonly DispatcherTimer _walkTimer = new();
    private ImageSource[] _walkFramesRight = [];
    private ImageSource[] _walkFramesLeft = [];
    private ImageSource[] _activeWalkFrames = [];
    private int _nextWalkFrame;
    private bool _isWalking;

    private void InitializeWalkAnimation()
    {
        _walkFramesRight = new ImageSource[WalkFootY.Length];
        _walkFramesLeft = new ImageSource[WalkFootY.Length];
        for (int i = 0; i < WalkFootY.Length; i++)
        {
            // 所有影格使用相同的角色高度，避免縮放不一致造成跳動。
            _walkFramesRight[i] = PetSpriteFactory.Create(
                $"Assets/luchi-walk-{i + 1}.png",
                1086,
                1448,
                WalkFootY[i] - WalkCharacterHeight,
                new Point(WalkAnchorX, WalkFootY[i]));
            _walkFramesLeft[i] = Mirror(_walkFramesRight[i]);
        }

        _walkTimer.Interval = TimeSpan.FromMilliseconds(WalkFrameIntervalMs);
        _walkTimer.Tick += (_, _) =>
        {
            if (_state == PetState.Walking)
            {
                ShowNextWalkFrame();
            }
            else
            {
                _walkTimer.Stop();
            }
        };
    }

    // 以畫布中線水平翻轉；腳底錨點位於中線上，翻轉後位置不變。
    private static ImageSource Mirror(ImageSource sprite)
    {
        var group = new DrawingGroup
        {
            Transform = new ScaleTransform(-1, 1, WalkMirrorAxisX, 0)
        };
        group.Children.Add(((DrawingImage)sprite).Drawing);

        var result = new DrawingImage(group);
        result.Freeze();
        return result;
    }

    private void StartWalkAnimation(bool movingRight)
    {
        PauseIdleBlink();
        _activeWalkFrames = movingRight ? _walkFramesRight : _walkFramesLeft;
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
        PetImage.Source = _activeWalkFrames[_nextWalkFrame];
        _nextWalkFrame = (_nextWalkFrame + 1) % _activeWalkFrames.Length;
    }
}
