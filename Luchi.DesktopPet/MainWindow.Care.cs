using System.Windows.Controls;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Luchi.DesktopPet;

// 照顧系統的視窗端：定時結算、餵食選單、狀態顯示與存檔。規則在 PetCare。
public partial class MainWindow
{
    private static readonly TimeSpan CareTickInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan FeedDuration = TimeSpan.FromSeconds(3);

    private static readonly (string Label, PetFood Value)[] FoodChoices =
    [
        ("飯糰", PetFood.RiceBall),
        ("蛋糕", PetFood.Cake),
        ("茶", PetFood.Tea)
    ];

    private readonly DispatcherTimer _careTimer = new() { Interval = CareTickInterval };
    private PetCare _care = null!;
    private FeedResult _feedResult;
    private PetFood _fedFood;

    private string CareStatus =>
        $"飽足 {Math.Round(_care.Satiety)}　心情 {Math.Round(_care.Mood)}";

    private void InitializeCare()
    {
        _care = new PetCare(_settings.Satiety, _settings.Mood);

        _careTimer.Tick += (_, _) =>
        {
            // 睡著、隱藏或最小化時暫停。
            if (_state is PetState.Sleeping or PetState.Suspended)
            {
                return;
            }

            _care.Tick(CareTickInterval, _state == PetState.Sad);
            SaveCare();
        };
        _careTimer.Start();
    }

    private void SaveCare()
    {
        _settings.Satiety = Math.Round(_care.Satiety, 2);
        _settings.Mood = Math.Round(_care.Mood, 2);
        _settings.Save();
    }

    private void Feed(PetFood food)
    {
        if (!_machine.CanBeFed)
        {
            return;
        }

        FeedResult result = _care.Feed(food, DateTime.Now);
        if (result == FeedResult.CoolingDown)
        {
            return;
        }

        _feedResult = result;
        _fedFood = food;
        SaveCare();
        _greetAfterDrag = false;
        _machine.Fed();
    }

    private void PlayFeeding()
    {
        ResetPetScale();

        if (_feedResult == FeedResult.Full)
        {
            PetImage.Source = _idleSprite;
            ShowSpeechBubble(_dialogue.Pick(DialogueKind.Full));
        }
        else
        {
            PetImage.Source = _happySprite;
            PlayClickAnimation();
            ShowSpeechBubble(_dialogue.Pick(_fedFood switch
            {
                PetFood.RiceBall => DialogueKind.AteRiceBall,
                PetFood.Cake => DialogueKind.AteCake,
                _ => DialogueKind.DrankTea
            }));
        }

        _interactionTimer.Interval = FeedDuration;
    }

    private bool CanFeed(PetFood food) =>
        _machine.CanBeFed && !_care.IsCoolingDown(food, DateTime.Now);

    // 右鍵選單最上方的狀態列與「餵食」子選單。
    private void InitializeCareMenu()
    {
        var menu = (System.Windows.Controls.ContextMenu)SettingsMenuItem.Parent;
        var statusItem = new MenuItem { IsEnabled = false };
        var feedItem = new MenuItem { Header = "餵食" };
        var foodItems = new List<(MenuItem Item, PetFood Value)>();

        foreach (var (label, value) in FoodChoices)
        {
            var item = new MenuItem { Header = label };
            item.Click += (_, _) => Feed(value);
            foodItems.Add((item, value));
            feedItem.Items.Add(item);
        }

        menu.Items.Insert(0, statusItem);
        menu.Items.Insert(1, feedItem);
        menu.Items.Insert(2, new Separator());

        menu.Opened += (_, _) =>
        {
            statusItem.Header = CareStatus;

            foreach (var (item, value) in foodItems)
            {
                item.IsEnabled = CanFeed(value);
            }
        };
    }

    // 系統匣選單的狀態列與「餵食」子選單。
    private void AddCareTrayItems(Forms.ContextMenuStrip menu)
    {
        var statusItem = new Forms.ToolStripMenuItem { Enabled = false };
        var feedItem = new Forms.ToolStripMenuItem("餵食");
        var foodItems = new List<(Forms.ToolStripMenuItem Item, PetFood Value)>();

        foreach (var (label, value) in FoodChoices)
        {
            var item = new Forms.ToolStripMenuItem(label);
            item.Click += (_, _) => Feed(value);
            foodItems.Add((item, value));
            feedItem.DropDownItems.Add(item);
        }

        menu.Items.Insert(0, statusItem);
        menu.Items.Insert(1, feedItem);
        menu.Items.Insert(2, new Forms.ToolStripSeparator());

        menu.Opening += (_, _) =>
        {
            statusItem.Text = CareStatus;

            foreach (var (item, value) in foodItems)
            {
                item.Enabled = CanFeed(value);
            }
        };
    }
}
