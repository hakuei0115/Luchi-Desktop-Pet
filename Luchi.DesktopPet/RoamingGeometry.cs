using Drawing = System.Drawing;

namespace Luchi.DesktopPet;

// 漫遊的路線規則。都是不依賴視窗的純函式，座標一律使用實體螢幕像素。
internal static class RoamingGeometry
{
    internal static bool CanRoamWithinWorkArea(Drawing.Rectangle bounds, Drawing.Rectangle workArea) =>
        bounds.Width > 0 && bounds.Width <= workArea.Width && bounds.Height > 0 &&
        bounds.Height <= workArea.Height &&
        workArea.IntersectsWith(bounds);

    internal static bool IsRoamingStepAllowed(
        Drawing.Rectangle bounds, Drawing.Rectangle workArea, Drawing.Point next, Drawing.Point destination)
    {
        int leftLimit = workArea.Left;
        int rightLimit = workArea.Right - bounds.Width;
        int topLimit = workArea.Top;
        int bottomLimit = workArea.Bottom - bounds.Height;

        // A partly clipped window can step inward before it fully reenters the work area.
        return workArea.Contains(new Drawing.Rectangle(destination, bounds.Size)) &&
            next.X >= Math.Min(bounds.Left, leftLimit) && next.X <= Math.Max(bounds.Left, rightLimit) &&
            next.Y >= Math.Min(bounds.Top, topLimit) && next.Y <= Math.Max(bounds.Top, bottomLimit);
    }

    // 漫遊這一趟要走多遠（實體像素）。多數時候走短距離（邏輯像素乘上縮放），
    // 偶爾（isFar）走很遠，距離是工作區寬度的 35%～70%，讓她慢慢逛遍整個螢幕。
    // roll 是 0～1 的亂數。
    internal static int ChooseRoamingDistance(
        bool isFar, double roll, int minLogical, int maxLogical, double scale, int workAreaWidth)
    {
        roll = Math.Clamp(roll, 0, 1);
        return isFar
            ? (int)Math.Round((0.35 + 0.35 * roll) * workAreaWidth)
            : (int)Math.Round((minLogical + (maxLogical - minLogical) * roll) * scale);
    }

    // 休息地點：離她比較近的那一側的底部角落，視窗貼著工作區底部與側邊。
    internal static Drawing.Point SelectRestTarget(Drawing.Rectangle bounds, Drawing.Rectangle workArea)
    {
        int leftLimit = workArea.Left;
        int rightLimit = Math.Max(leftLimit, workArea.Right - bounds.Width);
        int centerX = bounds.Left + bounds.Width / 2;
        int workCenterX = workArea.Left + workArea.Width / 2;
        int x = centerX < workCenterX ? leftLimit : rightLimit;
        int y = Math.Max(workArea.Top, workArea.Bottom - bounds.Height);
        return new Drawing.Point(x, y);
    }

    // 已經在休息地點附近（水平方向）就不用特地走過去。
    internal static bool IsAtRestSpot(Drawing.Rectangle bounds, Drawing.Point restTarget, int tolerance) =>
        Math.Abs(bounds.Left - restTarget.X) <= tolerance;

    internal static int SelectRoamingTarget(
        Drawing.Rectangle bounds, Drawing.Rectangle workArea, int distance, int minimumDistance, bool preferLeft)
    {
        int leftLimit = workArea.Left;
        int rightLimit = workArea.Right - bounds.Width;
        if (bounds.Left < leftLimit)
        {
            return Math.Clamp(bounds.Left + distance, leftLimit, rightLimit);
        }

        if (bounds.Left > rightLimit)
        {
            return Math.Clamp(bounds.Left - distance, leftLimit, rightLimit);
        }

        int left = Math.Max(leftLimit, bounds.Left - distance);
        int right = Math.Min(rightLimit, bounds.Left + distance);
        int preferred = preferLeft ? left : right;
        int other = preferLeft ? right : left;
        int available = Math.Abs(preferred - bounds.Left);
        return available < minimumDistance && Math.Abs(other - bounds.Left) > available ? other : preferred;
    }
}
