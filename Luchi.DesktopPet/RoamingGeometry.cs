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
