using Drawing = System.Drawing;

namespace Luchi.DesktopPet;

// 地面與掉落的規則。都是不依賴視窗的純函式，座標一律使用實體螢幕像素。
// 視窗下緣和腳底之間有一段透明留白（footGap），所以「地面」是把工作區下緣
// 往下延伸 footGap：視窗下緣貼著地面時，腳底剛好踩在工作列上緣。
internal static class GroundGeometry
{
    // 掉落的重力（邏輯像素／秒²，實際使用時乘上 DPI 與角色大小）。
    internal const double Gravity = 3000;

    // 離地面這麼近（實體像素）就當作已經站在地上。
    internal const int LandedTolerance = 4;

    internal static Drawing.Rectangle GroundArea(Drawing.Rectangle workArea, int footGap) =>
        new(workArea.Left, workArea.Top, workArea.Width, workArea.Height + Math.Max(0, footGap));

    // 站在地上時視窗的 Top。
    internal static int GroundTop(Drawing.Rectangle bounds, Drawing.Rectangle groundArea) =>
        Math.Max(groundArea.Top, groundArea.Bottom - bounds.Height);

    internal static bool IsAboveGround(
        Drawing.Rectangle bounds, Drawing.Rectangle groundArea, int tolerance = LandedTolerance) =>
        bounds.Top < GroundTop(bounds, groundArea) - tolerance;

    // 自由落體：從 startTop 開始，經過 elapsedSeconds 後的視窗 Top，最低停在地面。
    internal static int FallTop(int startTop, int groundTop, double elapsedSeconds, double gravity)
    {
        double distance = 0.5 * gravity * elapsedSeconds * elapsedSeconds;
        return (int)Math.Min(groundTop, Math.Round(startTop + distance));
    }
}
