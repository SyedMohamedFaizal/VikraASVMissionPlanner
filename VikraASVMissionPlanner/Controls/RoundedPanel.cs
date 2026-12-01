using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VikraASVMissionPlanner
{
    internal sealed class RoundedPanel : ThemeAwareControl
    {
        public Color FillColor { get; set; }
        public int Radius { get; set; } = 6;

        public RoundedPanel()
        {
            DoubleBuffered = true;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            using (GraphicsPath path =
                UiDrawing.CreateRoundedRectangle(
                    new Rectangle(0, 0, Width, Height),
                    Radius))
            {
                Region = new Region(path);
            }
        }

        protected override void OnThemeChanged()
        {
            if (Theme != null)
                FillColor = Theme.PanelAlt;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Radius <= 0 || Width <= 2 || Height <= 2)
            {
                base.OnPaintBackground(e);
                return;
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (GraphicsPath path = UiDrawing.CreateRoundedRectangle(
                new Rectangle(0, 0, Width - 1, Height - 1), Radius))
            using (SolidBrush brush = new SolidBrush(FillColor))
            using (Pen pen = new Pen(
                Color.FromArgb(
                    40,
                    60,
                    90),
                1f))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }
}
