using System.Windows.Controls;
using Forms = System.Windows.Forms;

namespace Luchi.DesktopPet;

// 設定選單：右鍵選單與系統匣選單共用同一份 _settings，變更後立即儲存。
// 漫遊開關與頻率在下一次漫遊倒數生效，速度在下一次走路生效。
public partial class MainWindow
{
    private readonly PetSettings _settings = PetSettings.Load();

    private static readonly (string Label, RoamingFrequency Value)[]
        FrequencyChoices =
        [
            ("少", RoamingFrequency.Low),
            ("中", RoamingFrequency.Medium),
            ("多", RoamingFrequency.High)
        ];

    private static readonly (string Label, WalkSpeed Value)[] SpeedChoices =
    [
        ("慢", WalkSpeed.Slow),
        ("中", WalkSpeed.Medium),
        ("快", WalkSpeed.Fast)
    ];

    private static readonly (string Label, ChatterFrequency Value)[] ChatterChoices =
    [
        ("關", ChatterFrequency.Off),
        ("少", ChatterFrequency.Low),
        ("中", ChatterFrequency.Medium),
        ("多", ChatterFrequency.High)
    ];

    private static readonly (string Label, PetSize Value)[] SizeChoices =
    [
        ("小（75%）", PetSize.Small),
        ("中（100%）", PetSize.Normal),
        ("大（125%）", PetSize.Large),
        ("特大（150%）", PetSize.XLarge),
        ("超大（200%）", PetSize.Huge)
    ];

    private Action _syncTraySettings = () => { };

    private static void AddToggle(MenuItem parent, string label, Func<bool> read, Action<bool> write)
    {
        var item = new MenuItem { Header = label, IsCheckable = true, IsChecked = read() };
        item.Click += (_, _) => write(item.IsChecked);
        parent.SubmenuOpened += (_, _) => item.IsChecked = read();
        parent.Items.Add(item);
    }

    private static void AddToggle(Forms.ToolStripMenuItem parent, string label, Func<bool> read, Action<bool> write)
    {
        var item = new Forms.ToolStripMenuItem(label) { CheckOnClick = true, Checked = read() };
        item.Click += (_, _) => write(item.Checked);
        parent.DropDownOpening += (_, _) => item.Checked = read();
        parent.DropDownItems.Add(item);
    }

    private bool _contextLineVisible;
    private bool _greetAfterDrag;
    private bool CanShowContext => _settings.ContextualBehaviorEnabled &&
        _settings.ChatterFrequency != ChatterFrequency.Off;

    private void ShowContextLine(DialogueKind baseline, bool returning)
    {
        var line = PetContextPolicy.Line(baseline, _settings.ContextualBehaviorEnabled,
            _settings.ChatterFrequency == ChatterFrequency.Off, returning, DateTime.Now.Hour,
            Random.Shared.NextDouble);
        _contextLineVisible = line != baseline;
        ShowSpeechBubble(_dialogue.Pick(line));
    }

    private void CancelContextLine()
    {
        _greetAfterDrag = false;
        if (!_contextLineVisible)
            return;
        _contextLineVisible = false;
        HideSpeechBubble(immediate: true);
        if (_machine.Interaction == InteractionKind.ReturnGreeting && _state == PetState.Interacting)
            _machine.InteractionTimerElapsed();
    }

    private void SetContextEnabled(bool enabled)
    {
        _settings.ContextualBehaviorEnabled = enabled;
        _settings.Save();
        if (!enabled)
            CancelContextLine();
        if (_state == PetState.Idle)
            StartIdleActionCountdown();
    }

    private void SetRoamingEnabled(bool enabled)
    {
        _settings.RoamingEnabled = enabled;
        _settings.Save();
    }

    private void SetRoamingFrequency(RoamingFrequency frequency)
    {
        _settings.RoamingFrequency = frequency;
        _settings.Save();
    }

    private void SetChatterFrequency(ChatterFrequency frequency)
    {
        _settings.ChatterFrequency = frequency;
        if (frequency == ChatterFrequency.Off)
        {
            CancelContextLine();
            if (CurrentActionDialogue.HasValue || _dreaming ||
                (_state == PetState.Interacting && _machine.Interaction == InteractionKind.Seeking))
                HideSpeechBubble(immediate: true);
            _bubbles.FinishHiding();
        }
        _settings.Save();
        ScheduleChatter();
    }

    private void SetWalkSpeed(WalkSpeed speed)
    {
        _settings.WalkSpeed = speed;
        _settings.Save();
    }

    // 右鍵選單（WPF）的「設定」子選單。
    private void InitializeSettingsMenu()
    {
        var roamingItem = new MenuItem
        {
            Header = "啟用漫遊",
            IsCheckable = true
        };

        var frequencyItem = new MenuItem { Header = "漫遊頻率" };
        var frequencyItems = new List<(MenuItem Item, RoamingFrequency Value)>();

        foreach (var (label, value) in FrequencyChoices)
        {
            var item = new MenuItem { Header = label, IsCheckable = true };
            frequencyItems.Add((item, value));
            frequencyItem.Items.Add(item);
        }

        var speedItem = new MenuItem { Header = "走路速度" };
        var speedItems = new List<(MenuItem Item, WalkSpeed Value)>();

        foreach (var (label, value) in SpeedChoices)
        {
            var item = new MenuItem { Header = label, IsCheckable = true };
            speedItems.Add((item, value));
            speedItem.Items.Add(item);
        }

        var chatterItem = new MenuItem { Header = "說話頻率" };
        var chatterItems = new List<(MenuItem Item, ChatterFrequency Value)>();

        foreach (var (label, value) in ChatterChoices)
        {
            var item = new MenuItem { Header = label, IsCheckable = true };
            chatterItems.Add((item, value));
            chatterItem.Items.Add(item);
        }

        var sizeItem = new MenuItem { Header = "角色大小" };
        var sizeItems = new List<(MenuItem Item, PetSize Value)>();

        foreach (var (label, value) in SizeChoices)
        {
            var item = new MenuItem { Header = label, IsCheckable = true };
            sizeItems.Add((item, value));
            sizeItem.Items.Add(item);
        }

        void Sync()
        {
            foreach (var (item, value) in chatterItems)
            {
                item.IsChecked = value == _settings.ChatterFrequency;
            }

            double workHeight = WorkAreaHeightDip();

            foreach (var (item, value) in sizeItems)
            {
                item.IsChecked = value == _settings.Size;
                item.Visibility = PetSizing.IsAvailable(value, workHeight)
                    ? System.Windows.Visibility.Visible
                    : System.Windows.Visibility.Collapsed;
            }

            roamingItem.IsChecked = _settings.RoamingEnabled;

            foreach (var (item, value) in frequencyItems)
            {
                item.IsChecked = value == _settings.RoamingFrequency;
            }

            foreach (var (item, value) in speedItems)
            {
                item.IsChecked = value == _settings.WalkSpeed;
            }
        }

        roamingItem.Click += (_, _) =>
            SetRoamingEnabled(roamingItem.IsChecked);

        foreach (var (item, value) in frequencyItems)
        {
            item.Click += (_, _) =>
            {
                SetRoamingFrequency(value);
                Sync();
            };
        }

        foreach (var (item, value) in speedItems)
        {
            item.Click += (_, _) =>
            {
                SetWalkSpeed(value);
                Sync();
            };
        }

        foreach (var (item, value) in sizeItems)
        {
            item.Click += (_, _) =>
            {
                SetPetSize(value);
                Sync();
            };
        }

        AddToggle(SettingsMenuItem, "動畫效果", () => _settings.AnimationEffectsEnabled, SetAnimationEffectsEnabled);
        AddToggle(SettingsMenuItem, "抱雞噗噗", () => _settings.HugChickEnabled, enabled => SetRestEnabled(PoseMetrics.HugChick, enabled));
        AddToggle(SettingsMenuItem, "看星星", () => _settings.StargazeEnabled, enabled => SetRestEnabled(PoseMetrics.Stargaze, enabled));
        AddToggle(SettingsMenuItem, "坐下休息", () => _settings.SitRestEnabled, enabled => SetRestEnabled(PoseMetrics.SitRest, enabled));
        AddToggle(SettingsMenuItem, "趴著休息", () => _settings.ProneRestEnabled, enabled => SetRestEnabled(PoseMetrics.ProneRest, enabled));
        AddToggle(SettingsMenuItem, "被拎起姿勢", () => _settings.DraggedPoseEnabled, SetDraggedPoseEnabled);
        AddToggle(SettingsMenuItem, "分段睡眠", () => _settings.StagedSleepEnabled, SetStagedSleepEnabled);
        AddToggle(SettingsMenuItem, "靠近時看向游標", () => _settings.GazeTrackingEnabled, SetGazeEnabled);
        AddToggle(SettingsMenuItem, "摸頭、輕戳與找主人", () => _settings.NaturalTouchEnabled, SetNaturalTouchEnabled);
        AddToggle(SettingsMenuItem, "時段對話與心情動作", () => _settings.ContextualBehaviorEnabled, SetContextEnabled);
        SettingsMenuItem.Items.Add(roamingItem);
        SettingsMenuItem.Items.Add(frequencyItem);
        SettingsMenuItem.Items.Add(speedItem);
        foreach (var (item, value) in chatterItems)
        {
            item.Click += (_, _) =>
            {
                SetChatterFrequency(value);
                Sync();
            };
        }

        SettingsMenuItem.Items.Add(chatterItem);
        SettingsMenuItem.Items.Add(sizeItem);
        SettingsMenuItem.SubmenuOpened += (_, _) => Sync();
        Sync();
    }

    // 系統匣選單（WinForms）的「設定」子選單。
    private Forms.ToolStripMenuItem CreateTraySettingsMenu()
    {
        var settingsItem = new Forms.ToolStripMenuItem("設定");

        var roamingItem = new Forms.ToolStripMenuItem("啟用漫遊")
        {
            CheckOnClick = true
        };

        var frequencyItem = new Forms.ToolStripMenuItem("漫遊頻率");
        var frequencyItems =
            new List<(Forms.ToolStripMenuItem Item, RoamingFrequency Value)>();

        foreach (var (label, value) in FrequencyChoices)
        {
            var item = new Forms.ToolStripMenuItem(label);
            frequencyItems.Add((item, value));
            frequencyItem.DropDownItems.Add(item);
        }

        var speedItem = new Forms.ToolStripMenuItem("走路速度");
        var speedItems =
            new List<(Forms.ToolStripMenuItem Item, WalkSpeed Value)>();

        foreach (var (label, value) in SpeedChoices)
        {
            var item = new Forms.ToolStripMenuItem(label);
            speedItems.Add((item, value));
            speedItem.DropDownItems.Add(item);
        }

        var chatterItem = new Forms.ToolStripMenuItem("說話頻率");
        var chatterItems =
            new List<(Forms.ToolStripMenuItem Item, ChatterFrequency Value)>();

        foreach (var (label, value) in ChatterChoices)
        {
            var item = new Forms.ToolStripMenuItem(label);
            chatterItems.Add((item, value));
            chatterItem.DropDownItems.Add(item);
        }

        var sizeItem = new Forms.ToolStripMenuItem("角色大小");
        var sizeItems =
            new List<(Forms.ToolStripMenuItem Item, PetSize Value)>();

        foreach (var (label, value) in SizeChoices)
        {
            var item = new Forms.ToolStripMenuItem(label);
            sizeItems.Add((item, value));
            sizeItem.DropDownItems.Add(item);
        }

        void Sync()
        {
            foreach (var (item, value) in chatterItems)
            {
                item.Checked = value == _settings.ChatterFrequency;
            }

            double workHeight = WorkAreaHeightDip();

            foreach (var (item, value) in sizeItems)
            {
                item.Checked = value == _settings.Size;
                item.Visible = PetSizing.IsAvailable(value, workHeight);
            }

            roamingItem.Checked = _settings.RoamingEnabled;

            foreach (var (item, value) in frequencyItems)
            {
                item.Checked = value == _settings.RoamingFrequency;
            }

            foreach (var (item, value) in speedItems)
            {
                item.Checked = value == _settings.WalkSpeed;
            }
        }

        roamingItem.Click += (_, _) =>
            SetRoamingEnabled(roamingItem.Checked);

        foreach (var (item, value) in frequencyItems)
        {
            item.Click += (_, _) =>
            {
                SetRoamingFrequency(value);
                Sync();
            };
        }

        foreach (var (item, value) in speedItems)
        {
            item.Click += (_, _) =>
            {
                SetWalkSpeed(value);
                Sync();
            };
        }

        foreach (var (item, value) in sizeItems)
        {
            item.Click += (_, _) =>
            {
                SetPetSize(value);
                Sync();
            };
        }

        AddToggle(settingsItem, "動畫效果", () => _settings.AnimationEffectsEnabled, SetAnimationEffectsEnabled);
        AddToggle(settingsItem, "抱雞噗噗", () => _settings.HugChickEnabled, enabled => SetRestEnabled(PoseMetrics.HugChick, enabled));
        AddToggle(settingsItem, "看星星", () => _settings.StargazeEnabled, enabled => SetRestEnabled(PoseMetrics.Stargaze, enabled));
        AddToggle(settingsItem, "坐下休息", () => _settings.SitRestEnabled, enabled => SetRestEnabled(PoseMetrics.SitRest, enabled));
        AddToggle(settingsItem, "趴著休息", () => _settings.ProneRestEnabled, enabled => SetRestEnabled(PoseMetrics.ProneRest, enabled));
        AddToggle(settingsItem, "被拎起姿勢", () => _settings.DraggedPoseEnabled, SetDraggedPoseEnabled);
        AddToggle(settingsItem, "分段睡眠", () => _settings.StagedSleepEnabled, SetStagedSleepEnabled);
        AddToggle(settingsItem, "靠近時看向游標", () => _settings.GazeTrackingEnabled, SetGazeEnabled);
        AddToggle(settingsItem, "摸頭、輕戳與找主人", () => _settings.NaturalTouchEnabled, SetNaturalTouchEnabled);
        AddToggle(settingsItem, "時段對話與心情動作", () => _settings.ContextualBehaviorEnabled, SetContextEnabled);
        settingsItem.DropDownItems.Add(roamingItem);
        settingsItem.DropDownItems.Add(frequencyItem);
        settingsItem.DropDownItems.Add(speedItem);
        foreach (var (item, value) in chatterItems)
        {
            item.Click += (_, _) =>
            {
                SetChatterFrequency(value);
                Sync();
            };
        }

        settingsItem.DropDownItems.Add(chatterItem);
        settingsItem.DropDownItems.Add(sizeItem);

        _syncTraySettings = Sync;
        Sync();

        return settingsItem;
    }
}
