using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace Luchi.DesktopPet;

// 角色大小：視窗寬高乘上倍率，內容（圖片、對話氣泡）用 LayoutTransform 一起放大。
// 實際使用的檔位（_effectiveSize）可能比設定的小：目前螢幕放不下時自動退一檔。
public partial class MainWindow
{
    private PetSize _effectiveSize = PetSize.Normal;

    private double SizeFactor => PetSizing.Factor(_effectiveSize);

    // 目前所在螢幕工作區的高度（DIP）。尚未載入時用主螢幕。
    private double WorkAreaHeightDip()
    {
        if (!IsLoaded)
        {
            return SystemParameters.WorkArea.Height;
        }

        Forms.Screen screen = Forms.Screen.FromHandle(
            new WindowInteropHelper(this).Handle);

        return screen.WorkingArea.Height /
            VisualTreeHelper.GetDpi(this).DpiScaleY;
    }

    // 套用設定的大小。keepFootPosition 為 true 時，縮放後腳底中心維持原位並留在工作區內。
    private void ApplySize(bool keepFootPosition)
    {
        double oldFactor = SizeFactor;
        _effectiveSize = PetSizing.Resolve(
            _settings.Size,
            WorkAreaHeightDip());

        double factor = SizeFactor;
        double newWidth = PetSizing.BaseWindowWidth * factor;
        double newHeight = PetSizing.BaseWindowHeight * factor;

        RootGrid.LayoutTransform = new ScaleTransform(factor, factor);

        if (Width == newWidth && Height == newHeight)
        {
            return;
        }

        double oldWidth = Width;
        double oldHeight = Height;
        Width = newWidth;
        Height = newHeight;

        if (keepFootPosition && IsLoaded)
        {
            // 腳底（視窗下緣往上一個腳底留白）與水平中心維持不變。
            Left += (oldWidth - newWidth) / 2;
            Top += oldHeight - newHeight +
                PetSizing.FootGapBelowDip * (factor - oldFactor);
            KeepInsideWorkArea();
        }
    }

    private void KeepInsideWorkArea()
    {
        Forms.Screen screen = Forms.Screen.FromHandle(
            new WindowInteropHelper(this).Handle);

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double left = screen.WorkingArea.Left / dpi.DpiScaleX;
        double top = screen.WorkingArea.Top / dpi.DpiScaleY;
        double right = screen.WorkingArea.Right / dpi.DpiScaleX;
        // 視窗下緣可以延伸到工作區下緣之下一個腳底留白，讓腳底踩在工作列上緣。
        double bottom = screen.WorkingArea.Bottom / dpi.DpiScaleY +
            PetSizing.FootGapBelowDip * SizeFactor;

        Left = Math.Max(left, Math.Min(Left, right - Width));
        Top = Math.Max(top, Math.Min(Top, bottom - Height));
    }

    private void SetPetSize(PetSize size)
    {
        _settings.Size = size;
        _settings.Save();
        ApplySize(keepFootPosition: true);
    }
}
