using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace VikraASVMissionPlanner.UI
{
    /// <summary>
    /// Handles coordinate transformation, hit testing, and overlay rendering
    /// for detected targets displayed over camera feeds in a PictureBox.
    /// </summary>
    public static class TargetOverlayRenderer
    {
        public static RectangleF GetTargetDisplayRectangle(TargetData target, PictureBox pictureBox)
        {
            if (target == null || pictureBox == null)
                return RectangleF.Empty;

            float srcX = target.PixelX;
            float srcY = target.PixelY;
            float srcW = target.Width;
            float srcH = target.Height;

            float drawX = srcX;
            float drawY = srcY;
            float drawW = srcW;
            float drawH = srcH;

            bool isImageNull = (pictureBox.Image == null);
            bool hasSenderFrame = (target.FrameWidth > 0 && target.FrameHeight > 0);
            float viewScale = 1.0f;
            float viewOffsetX = 0f;
            float viewOffsetY = 0f;

            if (!isImageNull &&
                pictureBox.Image.Width > 0 &&
                pictureBox.Image.Height > 0 &&
                pictureBox.ClientSize.Width > 0 &&
                pictureBox.ClientSize.Height > 0)
            {
                // If sender provided its own source frame dimensions (e.g. 640x480),
                // map bounding box from sender frame space to the displayed image space first.
                if (hasSenderFrame)
                {
                    float imgScaleX = (float)pictureBox.Image.Width / target.FrameWidth;
                    float imgScaleY = (float)pictureBox.Image.Height / target.FrameHeight;
                    srcX *= imgScaleX;
                    srcY *= imgScaleY;
                    srcW *= imgScaleX;
                    srcH *= imgScaleY;
                }

                viewScale = Math.Min(
                    (float)pictureBox.ClientSize.Width / pictureBox.Image.Width,
                    (float)pictureBox.ClientSize.Height / pictureBox.Image.Height);

                viewOffsetX = (pictureBox.ClientSize.Width - (pictureBox.Image.Width * viewScale)) / 2f;
                viewOffsetY = (pictureBox.ClientSize.Height - (pictureBox.Image.Height * viewScale)) / 2f;

                drawX = viewOffsetX + (srcX * viewScale);
                drawY = viewOffsetY + (srcY * viewScale);
                drawW = srcW * viewScale;
                drawH = srcH * viewScale;
            }
            else if (isImageNull &&
                hasSenderFrame &&
                pictureBox.ClientSize.Width > 0 &&
                pictureBox.ClientSize.Height > 0)
            {
                viewScale = Math.Min(
                    (float)pictureBox.ClientSize.Width / target.FrameWidth,
                    (float)pictureBox.ClientSize.Height / target.FrameHeight);

                viewOffsetX = (pictureBox.ClientSize.Width - (target.FrameWidth * viewScale)) / 2f;
                viewOffsetY = (pictureBox.ClientSize.Height - (target.FrameHeight * viewScale)) / 2f;

                drawX = viewOffsetX + (srcX * viewScale);
                drawY = viewOffsetY + (srcY * viewScale);
                drawW = srcW * viewScale;
                drawH = srcH * viewScale;
            }

            System.Diagnostics.Debug.WriteLine(
                $"[TARGET_VIEW_LAYER] Target: ({target.PixelX},{target.PixelY},{target.Width}x{target.Height}) | SenderFrame: {target.FrameWidth}x{target.FrameHeight} | ImageNull: {isImageNull} | Scale: {viewScale:F3} | Offset: ({viewOffsetX:F1},{viewOffsetY:F1}) | DrawRect: ({drawX:F1},{drawY:F1},{drawW:F1}x{drawH:F1})");

            return new RectangleF(drawX, drawY, drawW, drawH);
        }

        public static void RenderTargets(
            Graphics g,
            IEnumerable<TargetData> targets,
            TargetData selectedTarget,
            PictureBox pictureBox)
        {
            if (g == null || targets == null || pictureBox == null)
                return;

            foreach (var target in targets)
            {
                Color boxColor = (selectedTarget == target) ? Color.Lime : Color.Red;
                RectangleF rect = GetTargetDisplayRectangle(target, pictureBox);

                if (rect.Width <= 0 || rect.Height <= 0)
                    continue;

                using (Pen pen = new Pen(boxColor, 3))
                {
                    g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
                }
            }
        }

        public static TargetData HitTest(
            Point clickPoint,
            IEnumerable<TargetData> targets,
            PictureBox pictureBox)
        {
            if (targets == null || pictureBox == null)
                return null;

            foreach (var target in targets)
            {
                RectangleF rect = GetTargetDisplayRectangle(target, pictureBox);
                if (rect.Contains(clickPoint))
                {
                    return target;
                }
            }

            return null;
        }
    }
}
