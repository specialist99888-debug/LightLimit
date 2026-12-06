using UnityEngine;
namespace LightLimit
{
    public static class Palette
    {
        public static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        public static readonly Color Void = Hex("#080F19"), Panel = Hex("#111E2B"), Raised = Hex("#1B2C3B"),
            Line = Hex("#294050"), Ink = Hex("#ECF4ED"), Muted = Hex("#9BB3BC"), Accent = Hex("#ACE6CF"),
            Warm = Hex("#EDB986"), Violet = Hex("#A9A9EA"), Danger = Hex("#F4A89F");
        public static Color Form(int form) => form == 1 ? Warm : form == 2 ? Accent : form == 3 ? Warm : form == 4 ? Violet : Accent;
        public static Color Alpha(Color c, float a) { c.a = a; return c; }
    }
}
