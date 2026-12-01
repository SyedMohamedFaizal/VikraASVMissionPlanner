using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VikraASVMissionPlanner
{
    internal sealed class SectionPanel : ThemeAwareControl
    {
        private readonly Panel headerPanel;
        private readonly Label titleLabel;
        public Panel Content { get; private set; }

        public SectionPanel()
        {
            DoubleBuffered = true;
            headerPanel = new Panel { Dock = DockStyle.Top, Height = 30, Padding = new Padding(12, 6, 12, 6) };
            titleLabel = new Label
            {
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(10, 0),
                AutoSize = false,
                Height = 30
            };
            headerPanel.Controls.Add(titleLabel);
            titleLabel.BackColor = Color.Transparent;
            titleLabel.ForeColor = Color.White;
            Content = new Panel { Dock = DockStyle.Fill };
            Controls.Add(Content);
            Controls.Add(headerPanel);
        }

        public string Title
        {
            get { return titleLabel.Text; }
            set { titleLabel.Text = value.ToUpperInvariant(); }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (titleLabel != null) titleLabel.Width = Width - 20;
        }

        public new ThemeColors Theme
        {
            get => base.Theme;
            set
            {
                base.Theme = value;

                if (value != null)
                {
                    titleLabel.ForeColor = value.TextPrimary;
                    headerPanel.BackColor = value.PanelBackground;
                    Content.BackColor = value.PanelBackground;
                }

                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Theme == null || Width <= 2 || Height <= 2) return;
            BackColor = Theme.PanelBackground;
            headerPanel.BackColor = Theme.PanelBackground;
            Content.BackColor = Theme.PanelBackground;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = UiDrawing.CreateRoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (Pen bp = new Pen(Theme.Border))
            using (SolidBrush bg = new SolidBrush(Theme.PanelBackground))
            {
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(bp, path);
                e.Graphics.DrawLine(bp, 1, headerPanel.Height, Width - 2, headerPanel.Height);
            }
        }
    }
}
