using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Luchi.DesktopPet;

// 待機小動作：待機時偶爾自己打哈欠、伸懶腰、東張西望或沉思，播完回到待機。
// 什麼時候做由狀態機決定（只在 Idle 且沒有按著滑鼠），這裡負責挑動作與播放。
public partial class MainWindow
{
    // 待機多久後做下一個小動作（秒，範圍內隨機）。
    private static readonly (double Min, double Max) IdleActionIntervalSeconds = (14, 32);

    private readonly DispatcherTimer _idleActionTimer = new();
    private readonly DispatcherTimer _actionFrameTimer = new();
    private readonly Dictionary<string, ImageSource> _idleActionSprites = new();
    private (ImageSource Image, int HoldMilliseconds)[] _actionFrames = [];
    private int _nextActionFrame;
    private int? _lastIdleAction;

    // 打哈欠、伸懶腰與東張西望的影格，上方多留 300 像素給舉高的雙手。
    private static ImageSource LoadActionFrame(string name) =>
        PetSpriteFactory.Create(
            $"Assets/luchi-{name}.png",
            1186,
            1627,
            321,
            new Point(580, 1614));

    private void InitializeIdleActions()
    {
        var spriteNames = IdleActionCatalog.Actions.SelectMany(action => action)
            .Select(frame => frame.Sprite).Distinct();
        foreach (string name in spriteNames)
        {
            _idleActionSprites[name] = name switch
            {
                IdleActionCatalog.ThinkingSprite => PetSpriteFactory.Create("Assets/luchi-thinking.png",
                    1186, 1327, 22, new Point(598, 1289)),
                "stargaze" => _poses.Load(PoseMetrics.Stargaze),
                "hug-chick" => _poses.Load(PoseMetrics.HugChick),
                "sit-rest" => _poses.Load(PoseMetrics.SitRest),
                "prone-rest" => _poses.Load(PoseMetrics.ProneRest),
                _ => LoadActionFrame(name)
            };
        }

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
            (min + Random.Shared.NextDouble() * (max - min)) *
            PetContextPolicy.ActionInterval(_settings.ContextualBehaviorEnabled, _care));
        _idleActionTimer.Start();
    }

    // 進入 Interacting(IdleAction)：挑一個動作（不連續重複）並開始播放，
    // 互動計時器設成整段動作的長度。
    private void PlayIdleAction()
    {
        int index = IdleActionCatalog.Pick(_lastIdleAction, Random.Shared.Next, IsOnGround(),
            _machine.TimeUntilReading, _settings.SitRestEnabled, _settings.ProneRestEnabled,
            _settings.HugChickEnabled, _settings.StargazeEnabled, _machine.LocalTime);

        _lastIdleAction = index;
        _actionFrames = IdleActionCatalog.Actions[index]
            .Select(frame => (_idleActionSprites[frame.Sprite], frame.HoldMilliseconds(Random.Shared.Next)))
            .ToArray();
        _nextActionFrame = 0;

        ResetPetScale();
        HideSpeechBubble();
        ShowNextActionFrame();

        if (CurrentActionDialogue is { } kind &&
            PetDialogue.ShouldSpeakOnEntry(_settings.ChatterFrequency, Random.Shared.Next))
            ShowSpeechBubble(_dialogue.Pick(kind));

        _interactionTimer.Interval = TimeSpan.FromMilliseconds(
            _actionFrames.Sum(frame => frame.HoldMilliseconds));
    }

    private DialogueKind? CurrentActionDialogue =>
        _state == PetState.Interacting && _machine.Interaction == InteractionKind.IdleAction
            ? _poses.TargetPose?.Metrics.Asset switch
            {
                "luchi-hug-chick" => DialogueKind.HugChick,
                "luchi-stargaze" => DialogueKind.Stargaze,
                _ => null
            }
            : null;

    private void SetRestEnabled(PoseMetrics pose, bool enabled)
    {
        if (pose == PoseMetrics.SitRest)
            _settings.SitRestEnabled = enabled;
        else if (pose == PoseMetrics.ProneRest)
            _settings.ProneRestEnabled = enabled;
        else if (pose == PoseMetrics.HugChick)
            _settings.HugChickEnabled = enabled;
        else if (pose == PoseMetrics.Stargaze)
            _settings.StargazeEnabled = enabled;
        else
            throw new ArgumentOutOfRangeException(nameof(pose));
        _settings.Save();
        if (!enabled && _state == PetState.Interacting && _machine.Interaction == InteractionKind.IdleAction &&
            _poses.TargetPose?.Metrics == pose)
            _machine.InteractionTimerElapsed();
    }

    private void ShowNextActionFrame()
    {
        if (_nextActionFrame >= _actionFrames.Length)
        {
            _actionFrameTimer.Stop();
            return;
        }

        var frame = _actionFrames[_nextActionFrame++];
        _poses.Show(frame.Image, immediate: _nextActionFrame > 1);
        if (_nextActionFrame == _actionFrames.Length)
        {
            _actionFrameTimer.Stop();
            return;
        }
        _actionFrameTimer.Interval = TimeSpan.FromMilliseconds(frame.HoldMilliseconds);
        _actionFrameTimer.Start();
    }
}
