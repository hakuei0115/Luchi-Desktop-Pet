using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Luchi.DesktopPet
{
    public partial class MainWindow : Window
    {
        private readonly PosePresenter _poses;
        private readonly BubblePresenter _bubbles;
        private PoseSprite? _pressedPose;
        private Point _pressStartPosition;
        private readonly ImageSource _idleSprite;
        private readonly ImageSource _happySprite;
        private readonly ImageSource _waveSprite;
        private readonly ImageSource _sleepySprite;
        private readonly ImageSource _surprisedSprite;
        private readonly ImageSource _angrySprite;
        private readonly ImageSource _readingSprite;
        private readonly ImageSource _sadSprite;
        private readonly ImageSource _drowsySprite;

        private readonly Forms.ContextMenuStrip _trayMenu;
        private readonly Forms.NotifyIcon _trayIcon;
        private readonly Drawing.Icon _trayIconImage;

        public MainWindow()
        {
            InitializeComponent();
            _poses = new PosePresenter(this, PetImage);
            _bubbles = new BubblePresenter(SpeechBubble, BubbleText);
            ApplySize(keepFootPosition: false);
            PlaceAtStartupPosition();

            _idleSprite = InitializeIdleBlink();

            _happySprite = PetSpriteFactory.Create(
                "Assets/luchi-happy.png",
                1142,
                1377,
                31,
                new Point(568.5, 1365));

            _waveSprite = PetSpriteFactory.Create(
                "Assets/luchi-wave-2.png",
                1199,
                1312,
                11,
                new Point(552, 1302));

            _sleepySprite = PetSpriteFactory.Create(
                "Assets/luchi-sleepy-1.png",
                1186,
                1327,
                26,
                new Point(615, 1307));

            _surprisedSprite = PetSpriteFactory.Create(
                "Assets/luchi-surprised.png",
                1199,
                1312,
                17,
                new Point(604, 1294));

            _angrySprite = PetSpriteFactory.Create(
                "Assets/luchi-angry.png",
                1201,
                1310,
                19,
                new Point(581, 1298));

            _readingSprite = PetSpriteFactory.Create(
                "Assets/luchi-reading.png",
                1199,
                1312,
                37,
                new Point(590, 1284));

            _drowsySprite = PetSpriteFactory.Create(
                "Assets/luchi-drowsy.png",
                1186,
                1327,
                22,
                new Point(604, 1301));

            _sadSprite = PetSpriteFactory.Create(
                "Assets/luchi-sad.png",
                1211,
                1299,
                13,
                new Point(599, 1287));

            PetImage.Source = _idleSprite;

            InitializeSettingsMenu();
            InitializeRoaming();
            InitializePetState();
            InitializeMotion();
            InitializeCareMenu();

            _trayMenu = CreateTrayMenu();

            _trayIconImage = LoadTrayIcon();

            _trayIcon = new Forms.NotifyIcon
            {
                Icon = _trayIconImage,
                Text = "Luchi Desktop Pet",
                ContextMenuStrip = _trayMenu
            };

            _trayIcon.MouseDoubleClick += TrayIcon_MouseDoubleClick;
            _trayIcon.Visible = true;
        }

        // 一開始出現在主螢幕工作區的底部中央，腳底踩在工作列上緣。
        private void PlaceAtStartupPosition()
        {
            Rect work = SystemParameters.WorkArea;

            Left = work.Left + (work.Width - Width) / 2;
            Top = work.Bottom + PetSizing.FootGapBelowDip * SizeFactor - Height;
        }

        private static Drawing.Icon LoadTrayIcon()
        {
            var resource = Application.GetResourceStream(
                new Uri(
                    "pack://application:,,,/Assets/luchi.ico",
                    UriKind.Absolute));

            // 依系統小圖示尺寸（含 DPI 縮放）選用 .ico 內最接近的影像。
            using var stream = resource.Stream;
            return new Drawing.Icon(
                stream,
                Forms.SystemInformation.SmallIconSize);
        }

        private Forms.ContextMenuStrip CreateTrayMenu()
        {
            var menu = new Forms.ContextMenuStrip();

            var showItem = menu.Items.Add(
                "顯示露希",
                null,
                TrayShowMenuItem_Click);

            var hideItem = menu.Items.Add(
                "隱藏露希",
                null,
                TrayHideMenuItem_Click);

            menu.Items.Add(CreateTraySettingsMenu());

            menu.Items.Add(new Forms.ToolStripSeparator());

            menu.Items.Add(
                "離開",
                null,
                TrayExitMenuItem_Click);

            AddCareTrayItems(menu);

            menu.Opening += (sender, e) =>
            {
                _syncTraySettings();

                bool needsRestore =
                    !IsVisible || WindowState == WindowState.Minimized;

                showItem.Visible = needsRestore;
                hideItem.Visible = !needsRestore;
            };

            return menu;
        }

        private void ShowPet()
        {
            if (!IsVisible)
            {
                Show();
            }

            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }

            Activate();
        }

        private void HidePet()
        {
            // 先進入 Suspended，清除尚未完成的滑鼠操作，再隱藏視窗。
            TransitionTo(PetState.Suspended);
            Hide();
        }

        private void TrayShowMenuItem_Click(
            object? sender,
            EventArgs e)
        {
            ShowPet();
        }

        private void TrayHideMenuItem_Click(
            object? sender,
            EventArgs e)
        {
            HidePet();
        }

        private void TrayExitMenuItem_Click(
            object? sender,
            EventArgs e)
        {
            Close();
        }

        private void TrayIcon_MouseDoubleClick(
            object? sender,
            Forms.MouseEventArgs e)
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                ShowPet();
            }
        }

        private bool HasReachedDragThreshold(Point currentPosition)
        {
            double horizontalDistance =
                Math.Abs(currentPosition.X - _pressStartPosition.X);

            double verticalDistance =
                Math.Abs(currentPosition.Y - _pressStartPosition.Y);

            return horizontalDistance >=
                       SystemParameters.MinimumHorizontalDragDistance
                   || verticalDistance >=
                       SystemParameters.MinimumVerticalDragDistance;
        }

        private void EndPress()
        {
            _isPressPending = false;
            _pressedPose = null;
            RefreshBreathing();

            if (PetImage.IsMouseCaptured)
            {
                PetImage.ReleaseMouseCapture();
            }
        }

        private void PlayClickAnimation()
        {
            // 連續點擊時，先取消舊動畫並恢復原始大小。
            ResetPetScale();
            if (!EffectsActive)
                return;

            var animation = new DoubleAnimation
            {
                From = 1.0,
                To = 1.04,
                Duration = new Duration(TimeSpan.FromMilliseconds(160)),
                AutoReverse = true,
                FillBehavior = FillBehavior.Stop,
                EasingFunction = new SineEase
                {
                    EasingMode = EasingMode.EaseInOut
                }
            };

            PetScale.BeginAnimation(
                ScaleTransform.ScaleXProperty,
                animation,
                HandoffBehavior.SnapshotAndReplace);

            PetScale.BeginAnimation(
                ScaleTransform.ScaleYProperty,
                animation,
                HandoffBehavior.SnapshotAndReplace);
        }

        private void ResetPetScale()
        {
            PetScale.BeginAnimation(
                ScaleTransform.ScaleXProperty,
                null);

            PetScale.BeginAnimation(
                ScaleTransform.ScaleYProperty,
                null);

            PetScale.ScaleX = 1.0;
            PetScale.ScaleY = 1.0;
        }

        private void HideMenuItem_Click(
            object sender,
            RoutedEventArgs e)
        {
            HidePet();
        }

        private void ExitMenuItem_Click(
            object sender,
            RoutedEventArgs e)
        {
            Close();
        }

        private void Window_Closed(object? sender, EventArgs e)
        {
            TransitionTo(PetState.Suspended);
            _foreground.Dispose();
            _poses.Dispose();

            _interactionTimer.Stop();
            _interactionTimer.Tick -= InteractionTimer_Tick;

            _trayIcon.Visible = false;
            _trayIcon.MouseDoubleClick -= TrayIcon_MouseDoubleClick;
            _trayIcon.Dispose();

            _trayMenu.Dispose();
            _trayIconImage.Dispose();
        }

        private void PetImage_ImageFailed(
            object sender,
            ExceptionRoutedEventArgs e)
        {
            MessageBox.Show(
                e.ErrorException.ToString(),
                "露希圖片載入失敗",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
