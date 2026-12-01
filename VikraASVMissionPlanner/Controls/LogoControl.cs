using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VikraASVMissionPlanner
{
    internal sealed class LogoControl : ThemeAwareControl
    {
        public LogoControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width <= 8 || Height <= 8 || Theme == null) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(Theme.AccentBlue, 3.5F))
            {
                e.Graphics.DrawArc(pen, 2, 2, 22, 16, 205, 110);
                e.Graphics.DrawLine(pen, 6, 9, 26, 9);
                e.Graphics.DrawLine(pen, 7, 17, 23, 17);
            }
        }
    }
}
