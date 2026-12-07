namespace Luchi.DesktopPet;

internal enum TouchZone
{
    Head,
    Body
}

// 點擊位置的判定：圖片上方約 47%（臉與上半部頭髮）算頭，其餘算身體。純函式。
internal static class PetTouch
{
    internal const double HeadFraction = 0.47;

    // y 與 height 是點擊位置與圖片高度，單位相同（縮放後的比例不影響結果）。
    internal static TouchZone Classify(double y, double height) =>
        height > 0 && y / height < HeadFraction ? TouchZone.Head : TouchZone.Body;
}
