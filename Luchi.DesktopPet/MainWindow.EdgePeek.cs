using System.Windows.Media;
using Drawing = System.Drawing;

namespace Luchi.DesktopPet;

// 邊緣反應：漫遊走到螢幕左右邊緣時，停下來往螢幕外張望一下，再回到待機。
// 沒有專用素材：用東張西望的圖（視線朝向畫面右側），靠左邊緣時左右鏡像。
public partial class MainWindow
{
    private const int EdgePeekMilliseconds = 1800;

    private ImageSource? _edgePeekRight;
    private ImageSource? _edgePeekLeft;
    // 要往哪一側張望，在通知狀態機之前設定。
    private bool _edgePeekFacingRight;

    // 以畫布中線（腳底錨點 X = 140）左右鏡像，腳底位置不變。
    private static ImageSource Mirror(ImageSource source)
    {
        var group = new DrawingGroup { Transform = new ScaleTransform(-1, 1, 140, 0) };
        group.Children.Add(((DrawingImage)source).Drawing);
        group.Freeze();
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private void PlayEdgePeek()
    {
        _edgePeekRight ??= LoadActionFrame("look-1");
        _edgePeekLeft ??= Mirror(_edgePeekRight);

        ResetPetScale();
        HideSpeechBubble();
        PetImage.Source = _edgePeekFacingRight ? _edgePeekRight : _edgePeekLeft;
        _interactionTimer.Interval = TimeSpan.FromMilliseconds(EdgePeekMilliseconds);
    }

    // 走到邊緣：只有一般漫遊算（走去休息地點的角落不算）。
    private bool TryReactToEdge(Drawing.Rectangle workArea, Drawing.Point destination, int width)
    {
        if (_walkIsRest)
        {
            return false;
        }

        if (destination.X <= workArea.Left)
        {
            _edgePeekFacingRight = false;
        }
        else if (destination.X >= workArea.Right - width)
        {
            _edgePeekFacingRight = true;
        }
        else
        {
            return false;
        }

        _machine.EdgeReached();
        return true;
    }
}
