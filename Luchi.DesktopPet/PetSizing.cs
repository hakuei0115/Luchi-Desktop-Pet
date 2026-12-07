namespace Luchi.DesktopPet;

internal enum PetSize
{
    Small,
    Normal,
    Large,
    XLarge,
    Huge
}

// 角色大小的規則：倍率，以及目前螢幕放不放得下。都是不依賴視窗的純函式。
// 寬高單位是 WPF 的邏輯單位（DIP），已含 Windows 縮放比例。
internal static class PetSizing
{
    internal const double BaseWindowWidth = 300;
    internal const double BaseWindowHeight = 380;

    // 視窗下緣到腳底的透明留白（邏輯單位）：圖片畫布底部留白 10，加上畫布在列內置中的 10。
    internal const double FootGapBelowDip = 20;

    // 視窗高度最多占工作區高度的比例，留空間給漫遊與對話氣泡。
    internal const double MaxWorkAreaFraction = 0.8;

    internal static double Factor(PetSize size) => size switch
    {
        PetSize.Small => 0.75,
        PetSize.Large => 1.25,
        PetSize.XLarge => 1.5,
        PetSize.Huge => 2.0,
        _ => 1.0
    };

    internal static bool Fits(PetSize size, double workAreaHeightDip) =>
        BaseWindowHeight * Factor(size) <=
            workAreaHeightDip * MaxWorkAreaFraction;

    // 最小的一檔永遠可選，避免選單空掉。
    internal static bool IsAvailable(PetSize size, double workAreaHeightDip) =>
        size == PetSize.Small || Fits(size, workAreaHeightDip);

    // 設定的檔位放不下時，退到放得下的最大一檔。不改動儲存的設定。
    internal static PetSize Resolve(PetSize wanted, double workAreaHeightDip)
    {
        for (PetSize size = wanted; size > PetSize.Small; size--)
        {
            if (Fits(size, workAreaHeightDip))
            {
                return size;
            }
        }

        return PetSize.Small;
    }
}
