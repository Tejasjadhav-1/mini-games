using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Single source of truth for the Parlor Tabletop art bible colors.
    /// </summary>
    public static class Palette
    {
        public static readonly Color BoardWood = Hex("#E7CFA3");
        public static readonly Color FrameWood = Hex("#5C3422");
        public static readonly Color PocketDark = Hex("#18141A");
        public static readonly Color InlayLine = Hex("#8A4E32");
        public static readonly Color TableCloth = Hex("#1E352F");

        public static readonly Color CoinWhite = Hex("#F4E9D2");
        public static readonly Color CoinBlack = Hex("#2A2E37");
        public static readonly Color QueenRed = Hex("#D9383A");
        public static readonly Color StrikerGold = Hex("#F2B134");
        public static readonly Color StrikerInner = Hex("#FFF2CC");
        public static readonly Color FoulRed = Hex("#E04F5F");

        public static readonly Color KeyLightColor = Hex("#FFE8C8");
        public static readonly Color AmbientSky = Hex("#3A4A5E");
        public static readonly Color AmbientEquator = Hex("#2B2624");
        public static readonly Color AmbientGround = Hex("#18141A");

        public static readonly Color UiPanelBg = new Color(0.118f, 0.094f, 0.082f, 0.88f);
        public static readonly Color UiScrim = new Color(0.094f, 0.078f, 0.102f, 0.72f);
        public static readonly Color UiAccent = Hex("#F2B134");
        public static readonly Color UiTextLight = Hex("#F4E9D2");
        public static readonly Color UiTextMuted = new Color(0.957f, 0.914f, 0.824f, 0.70f);
        public static readonly Color UiButtonBg = Hex("#3A251B");

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }
    }
}
