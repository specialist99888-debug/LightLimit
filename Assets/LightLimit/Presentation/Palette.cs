using UnityEngine;
namespace LightLimit
{
    public static class Palette
    {
        public static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        public static readonly Color Void = Hex("#10111E"), Panel = Hex("#191C2B"), Raised = Hex("#2D3044"),
            Line = Hex("#55526A"), Ink = Hex("#F5F0E7"), Muted = Hex("#C1BBCC"), Accent = Hex("#F0C793"),
            Warm = Hex("#F2A775"), Violet = Hex("#B4ADFA"), Danger = Hex("#F4A89F");
        public static Color Form(int form) => form == 1 ? Warm : form == 2 ? Accent : form == 3 ? Warm : form == 4 ? Violet : Accent;
        public static Color Alpha(Color c, float a) { c.a = a; return c; }
    }
}
