using System.Drawing;

namespace VikraASVMissionPlanner
{
    internal sealed class ThemeColors
    {
        public Color AppBackground { get; set; }
        public Color HeaderBackground { get; set; }
        public Color PanelBackground { get; set; }
        public Color PanelAlt { get; set; }
        public Color Border { get; set; }
        public Color TextPrimary { get; set; }
        public Color TextSecondary { get; set; }
        public Color TextMuted { get; set; }
        public Color AccentBlue { get; set; }
        public Color Success { get; set; }
        public Color AccentYellow { get; set; }
        public Color AccentPurple { get; set; }
        public Color AccentRed { get; set; }

        public static ThemeColors CreateDark() => new ThemeColors
        {
            AppBackground = ColorTranslator.FromHtml("#0A0F1A"),
            HeaderBackground = ColorTranslator.FromHtml("#070D17"),
            PanelBackground = ColorTranslator.FromHtml("#0F1620"),
            PanelAlt = ColorTranslator.FromHtml("#151E2E"),
            Border = ColorTranslator.FromHtml("#1D2B40"),
            TextPrimary = Color.White,
            TextSecondary = ColorTranslator.FromHtml("#B8C7D9"),
            TextMuted = ColorTranslator.FromHtml("#6B7A8E"),
            AccentBlue = ColorTranslator.FromHtml("#2563EB"),
            Success = ColorTranslator.FromHtml("#22C55E"),
            AccentYellow = ColorTranslator.FromHtml("#FACC15"),
            AccentPurple = ColorTranslator.FromHtml("#A855F7"),
            AccentRed = ColorTranslator.FromHtml("#EF4444")
        };

        public static ThemeColors CreateLight() => new ThemeColors
        {
            AppBackground = ColorTranslator.FromHtml("#EEF2F7"),
            HeaderBackground = Color.White,
            PanelBackground = Color.White,
            PanelAlt = ColorTranslator.FromHtml("#E7EDF5"),
            Border = ColorTranslator.FromHtml("#C8D4E3"),
            TextPrimary = ColorTranslator.FromHtml("#0F172A"),
            TextSecondary = ColorTranslator.FromHtml("#334155"),
            TextMuted = ColorTranslator.FromHtml("#64748B"),
            AccentBlue = ColorTranslator.FromHtml("#2563EB"),
            Success = ColorTranslator.FromHtml("#16A34A"),
            AccentYellow = ColorTranslator.FromHtml("#CA8A04"),
            AccentPurple = ColorTranslator.FromHtml("#9333EA"),
            AccentRed = ColorTranslator.FromHtml("#DC2626")
        };
    }
}
