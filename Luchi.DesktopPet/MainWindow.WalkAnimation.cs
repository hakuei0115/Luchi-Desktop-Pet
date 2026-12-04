using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

public partial class MainWindow
{
    private const int WalkFrameIntervalMs = 120;
    private const double WalkCharacterHeight = 1330;
    private const double WalkAnchorX = 515;
    // 向左走的專用影格已對齊向右影格的鏡像（同尺寸 1086x1448），
    // 所以錨點 X 是 WalkAnchorX 的鏡像位置。
    private const int WalkImageWidth = 1086;
    private const double WalkAnchorXLeft = WalkImageWidth - WalkAnchorX;

    // 腳底（最低不透明像素）的 Y 座標，依 walk-1 ~ walk-5 順序。
    private static readonly int[] WalkFootY = [1388, 1362, 1342, 1368, 1356];
    // 向左走影格（walk-left-1 ~ 5）的腳底 Y 座標。
    private static readonly int[] WalkFootYLeft = [1382, 1372, 1346, 1368, 1367];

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
            _walkFramesLeft[i] = PetSpriteFactory.Create(
                $"Assets/luchi-walk-left-{i + 1}.png",
                1086,
                1448,
                WalkFootYLeft[i] - WalkCharacterHeight,
                new Point(WalkAnchorXLeft, WalkFootYLeft[i]));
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
