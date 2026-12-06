using UnityEngine;
using UnityEngine.UI;

namespace LightLimit
{
    internal static class ObservatoryArt
    {
        static Texture2D sky;
        static Texture2D instruments;
        public static Texture2D Instruments => instruments ? instruments : instruments = Resources.Load<Texture2D>("Observatory/Instruments");
        static Sprite surface;
        public static Texture2D Sky => sky ? sky : sky = Resources.Load<Texture2D>("Observatory/Celestial");

        public static Rect Tile(int index)
        {
            // Half a texel inset keeps neighbouring materials out of the bilinear footprint.
            return new Rect((index % 4 + .001f) / 4, (1 - index / 4 + .001f) / 2, .998f / 4, .998f / 2);
        }

        public static void Surface(Image image)
        {
            if (!surface)
            {
                var texture = Resources.Load<Texture2D>("Observatory/Surface");
                surface = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f,.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(20,20,20,20));
            }
            image.sprite = surface;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2;
        }
    }
}
