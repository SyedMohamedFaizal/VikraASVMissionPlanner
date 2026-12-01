using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VikraASVMissionPlanner
{
    internal sealed class ThemeToggleControl : ThemeAwareControl
    {
        private readonly Timer animationTimer;
        private float knobProgress;
        private bool isChecked;
        public event EventHandler ToggleChanged;

        public ThemeToggleControl()
        {
            Size = new Size(65, 26);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            animationTimer = new Timer { Interval = 15 };
            animationTimer.Tick += (s, e) =>
            {
                float target = isChecked ? 1F : 0F;
                float delta = target > knobProgress ? 0.16F : -0.16F;
                knobProgress += delta;
                if ((delta > 0 && knobProgress >= target) || (delta < 0 && knobProgress <= target))
                {
                    knobProgress = target;
                    animationTimer.Stop();
                }
                Invalidate();
            };
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                isChecked = value;
                knobProgress = isChecked ? 1F : 0F;
                Invalidate();
            }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            isChecked = !isChecked;
            animationTimer.Start();
            ToggleChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width <= 40 || Height <= 20 || Theme == null) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color back = isChecked ? Theme.AccentBlue : Theme.PanelAlt;
            using (GraphicsPath path = UiDrawing.CreateRoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2))
            using (SolidBrush brush = new SolidBrush(back))
            using (Pen pen = new Pen(Theme.Border))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
            using (SolidBrush sb = new SolidBrush(Theme.AccentYellow))
            using (SolidBrush mb = new SolidBrush(Color.White))
            {
                e.Graphics.FillEllipse(sb, 7, 7, 5, 5);
                e.Graphics.FillEllipse(mb, Width - 12, 7, 5, 5);
            }
            int kx = 3 + (int)((Width - 24) * knobProgress);

            using (SolidBrush kb = new SolidBrush(Color.White))
                e.Graphics.FillEllipse(kb, kx, 3, 18, 18);
        }
    }
}
