using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luchi.DesktopPet
{
    internal static class PetSpriteFactory
    {
        private const double CanvasSize = 280;

        public static ImageSource Create(
            string resourcePath,
            int expectedWidth,
            int expectedHeight,
            double headTopY,
            Point footAnchor)
        {
            var bitmap = Load(resourcePath, expectedWidth, expectedHeight);

            if (headTopY < 0
                || footAnchor.Y <= headTopY
                || footAnchor.Y >= bitmap.PixelHeight
                || footAnchor.X < 0
                || footAnchor.X >= bitmap.PixelWidth)
            {
                throw new ArgumentException(
                    $"{resourcePath} 的角色高度或腳底錨點設定不正確。");
            }

            double sourceCharacterHeight =
                footAnchor.Y - headTopY;

            double scale =
                PoseMetrics.TargetStandingHeight / sourceCharacterHeight;

            double left =
                PoseMetrics.CanvasContact.X - footAnchor.X * scale;

            double top =
                PoseMetrics.CanvasContact.Y - footAnchor.Y * scale;

            var imageBounds = new Rect(
                left,
                top,
                bitmap.PixelWidth * scale,
                bitmap.PixelHeight * scale);

            var canvasBounds = new Rect(
                0,
                0,
                CanvasSize,
                CanvasSize);

            return Draw(bitmap, imageBounds, new RectangleGeometry(canvasBounds), false);
        }

        internal static PoseSprite CreatePose(PoseMetrics metrics, bool mirror = false) =>
            new(metrics, Load($"Luchi.DesktopPet;component/Assets/{metrics.Asset}.png", metrics.Width, metrics.Height), mirror);

        internal static ImageSource Draw(BitmapSource bitmap, Rect bounds, Geometry clip, bool mirror)
        {
            var drawing = new DrawingGroup();
            using (var context = drawing.Open())
            {
                context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, CanvasSize, CanvasSize));
                if (mirror)
                    context.PushTransform(new ScaleTransform(-1, 1, 140, 0));
                context.PushClip(clip);
                context.DrawImage(bitmap, bounds);
                context.Pop();
                if (mirror)
                    context.Pop();
            }
            var result = new DrawingImage(drawing);
            result.Freeze();
            return result;
        }

        private static BitmapImage Load(string resourcePath, int expectedWidth, int expectedHeight)
        {
            var bitmap = new BitmapImage();

            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(
                $"pack://application:,,,/{resourcePath}",
                UriKind.Absolute);
            bitmap.EndInit();

            if (bitmap.PixelWidth != expectedWidth
                || bitmap.PixelHeight != expectedHeight)
            {
                throw new InvalidOperationException(
                    $"{resourcePath} 的尺寸為 "
                    + $"{bitmap.PixelWidth} × {bitmap.PixelHeight}，"
                    + $"預期為 {expectedWidth} × {expectedHeight}。"
                    + "請確認使用的素材版本。");
            }

            bitmap.Freeze();
            return bitmap;
        }
    }
}
