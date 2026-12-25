using UnityEngine;

namespace PuzzleKit.Starter
{
    public static class CasualPalette
    {
        public static readonly Color BackdropDeepBlue = FromRgb(0x1B, 0x2A, 0x59);
        public static readonly Color SkyTopGlow = FromRgb(0x27, 0x41, 0x82);
        public static readonly Color WarmCreamCard = FromRgb(0xFF, 0xF9, 0xF0);
        public static readonly Color CardBevel = FromRgb(0xD9, 0xCB, 0xB8);
        public static readonly Color DarkHudPill = FromRgb(0x11, 0x1C, 0x3D);
        public static readonly Color EmeraldCta = FromRgb(0x27, 0xC9, 0x6A);
        public static readonly Color EmeraldBevel = FromRgb(0x1A, 0x8F, 0x4B);
        public static readonly Color SunnyGold = FromRgb(0xFF, 0xB8, 0x1C);
        public static readonly Color SunnyGoldBevel = FromRgb(0xC9, 0x82, 0x00);
        public static readonly Color AmethystGem = FromRgb(0xA8, 0x55, 0xF7);
        public static readonly Color AmethystBevel = FromRgb(0x73, 0x2B, 0xC4);
        public static readonly Color CoralAccent = FromRgb(0xFF, 0x5C, 0x6C);
        public static readonly Color CoralBevel = FromRgb(0xC4, 0x32, 0x42);
        public static readonly Color DarkInkText = FromRgb(0x1F, 0x29, 0x4A);
        public static readonly Color SecondaryInk = FromRgb(0x5C, 0x69, 0x8A);
        public static readonly Color WhiteText = FromRgb(0xFF, 0xFF, 0xFF);
        public static readonly Color DimBackdrop = new Color(0.05f, 0.08f, 0.18f, 0.72f);

        private static Color FromRgb(byte r, byte g, byte b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }
    }
}
