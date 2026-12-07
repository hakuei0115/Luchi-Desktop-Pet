using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

// 待機小動作：待機時偶爾自己打哈欠、伸懶腰或東張西望，依序播放一組影格後回到待機。
// 什麼時候做由狀態機決定（只在 Idle 且沒有按著滑鼠），這裡負責挑動作與播放。
public partial class MainWindow
{
    // 待機多久後做下一個小動作（秒，範圍內隨機）。
    private static readonly (double Min, double Max) IdleActionIntervalSeconds = (14, 32);

    private readonly DispatcherTimer _idleActionTimer = new();
    private readonly DispatcherTimer _actionFrameTimer = new();
    private (ImageSource Image, int HoldMilliseconds)[][] _idleActions = [];
    private (ImageSource Image, int HoldMilliseconds)[] _actionFrames = [];
    private int _nextActionFrame;
    private int? _lastIdleAction;

    // 小動作的影格都對齊到待機圖的比例與腳底位置，上方多留 300 像素給舉高的雙手。
    private static ImageSource LoadActionFrame(string name) =>
        PetSpriteFactory.Create(
            $"Assets/luchi-{name}.png",
            1186,
            1627,
            321,
            new Point(580, 1614));

    private void InitializeIdleActions()
    {
        _idleActions =
        [
            // 打哈欠：開始、張大嘴、結束（眼角有淚）。
            [
                (LoadActionFrame("yawn-1"), 500),
                (LoadActionFrame("yawn-2"), 1200),
                (LoadActionFrame("yawn-3"), 700)
            ],
            // 伸懶腰：舉到一半、雙手高舉、放鬆。
            [
                (LoadActionFrame("stretch-1"), 500),
                (LoadActionFrame("stretch-2"), 1300),
                (LoadActionFrame("stretch-3"), 500)
            ],
            // 東張西望：看左、看右、再看左。
            [
                (LoadActionFrame("look-1"), 900),
                (LoadActionFrame("look-2"), 1100),
                (LoadActionFrame("look-1"), 500)
            ]
        ];

        _idleActionTimer.Tick += (_, _) =>
        {
            _idleActionTimer.Stop();
            _machine.IdleActionTick();

            // 這次沒有做（例如正按著滑鼠）就重新倒數。
            if (_state == PetState.Idle)
            {
                StartIdleActionCountdown();
            }
        };

        _actionFrameTimer.Tick += (_, _) =>
        {
            if (_state == PetState.Interacting &&
                _machine.Interaction == InteractionKind.IdleAction)
            {
                ShowNextActionFrame();
            }
            else
            {
                _actionFrameTimer.Stop();
            }
        };
    }

    private void StartIdleActionCountdown()
    {
        _idleActionTimer.Stop();

        var (min, max) = IdleActionIntervalSeconds;
        _idleActionTimer.Interval = TimeSpan.FromSeconds(
            min + Random.Shared.NextDouble() * (max - min));
        _idleActionTimer.Start();
    }

    // 進入 Interacting(IdleAction)：挑一個動作（不連續重複）並開始播放，
    // 互動計時器設成整段動作的長度。
    private void PlayIdleAction()
    {
        int index = NoRepeat.Pick(
            _idleActions.Length,
            _lastIdleAction,
            Random.Shared.Next);

        _lastIdleAction = index;
        _actionFrames = _idleActions[index];
        _nextActionFrame = 0;

        ResetPetScale();
        HideSpeechBubble();
        ShowNextActionFrame();

        _interactionTimer.Interval = TimeSpan.FromMilliseconds(
            _actionFrames.Sum(frame => frame.HoldMilliseconds));
    }

    private void ShowNextActionFrame()
    {
        if (_nextActionFrame >= _actionFrames.Length)
        {
            _actionFrameTimer.Stop();
            return;
        }

        var frame = _actionFrames[_nextActionFrame++];
        PetImage.Source = frame.Image;
        _actionFrameTimer.Interval = TimeSpan.FromMilliseconds(frame.HoldMilliseconds);
        _actionFrameTimer.Start();
    }
}
