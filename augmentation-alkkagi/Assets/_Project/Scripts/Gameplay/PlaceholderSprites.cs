using UnityEngine;

namespace Alkkagi.Gameplay
{
    /// <summary>Runtime-generated sprites so M1 runs without art. Both are 1 unit across.</summary>
    public static class PlaceholderSprites
    {
        private const int CircleResolution = 128;

        private static Sprite _circle;
        private static Sprite _square;
        private static Sprite _ring;
        private static Sprite _thinRing;

        // A large outline (e.g. a reach circle several units across) keeps a thin stroke.
        private const int ThinRingResolution = 512;
        private const float ThinRingThickness = 0.02f;

        // Ring stroke as a fraction of the radius.
        private const float RingThickness = 0.16f;

        public static Sprite Circle => _circle != null ? _circle : _circle = CreateCircle();
        public static Sprite Square => _square != null ? _square : _square = CreateSquare();
        public static Sprite Ring => _ring != null ? _ring : _ring = CreateRing(CircleResolution, RingThickness);
        public static Sprite ThinRing => _thinRing != null ? _thinRing : _thinRing = CreateRing(ThinRingResolution, ThinRingThickness);

        private static Sprite CreateRing(int resolution, float thickness)
        {
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            float outer = resolution * 0.5f;
            float inner = outer * (1f - thickness);
            var pixels = new Color32[resolution * resolution];
            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float dx = x + 0.5f - outer;
                    float dy = y + 0.5f - outer;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    // Soft one-pixel edges on both sides of the stroke.
                    float alpha = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner);
                    pixels[y * resolution + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, resolution, resolution), new Vector2(0.5f, 0.5f), resolution);
        }

        private static Sprite CreateCircle()
        {
            var texture = new Texture2D(CircleResolution, CircleResolution, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            float radius = CircleResolution * 0.5f;
            var pixels = new Color32[CircleResolution * CircleResolution];
            for (int y = 0; y < CircleResolution; y++)
            {
                for (int x = 0; x < CircleResolution; x++)
                {
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    // One-pixel soft edge to avoid jaggies.
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * CircleResolution + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, CircleResolution, CircleResolution), new Vector2(0.5f, 0.5f), CircleResolution);
        }

        private static Sprite CreateSquare()
        {
            var texture = Texture2D.whiteTexture;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
        }
    }
}
