using System.Windows.Forms;

namespace VikraASVMissionPlanner
{
    internal abstract class ThemeAwareControl : Control
    {
        private ThemeColors theme;

        public virtual ThemeColors Theme
        {
            get => theme;
            set
            {
                if (theme != value)
                {
                    theme = value;
                    OnThemeChanged();
                    Invalidate();
                }
            }
        }

        protected virtual void OnThemeChanged() { }
    }
}
