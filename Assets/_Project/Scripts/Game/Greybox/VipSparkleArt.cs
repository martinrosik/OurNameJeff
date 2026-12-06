using UnityEngine;

namespace ResortEmpire.Game
{
    /// <summary>
    /// Placeholder sprite for the gold trail behind a VIP guest (<see cref="GuestCrowdView"/>): a soft white four-point
    /// sparkle with a glowing middle, tinted gold at runtime. Drawn once at runtime, so the scene needs no new assets;
    /// replaced by real art in the art pass.
    /// </summary>
    public static class VipSparkleArt
    {
        public const int Size = 32;

        private static Sprite _sprite;

        public static Sprite Get()
        {
            if (_sprite != null) return _sprite;

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "VipSparkle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };

            var pixels = new Color[Size * Size];
            float half = (Size - 1) / 2f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = Mathf.Abs(x - half) / half;
                    float dy = Mathf.Abs(y - half) / half;
                    float glow = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)) * 0.6f;
                    // Two thin rays (a plus) that taper towards the ends.
                    float rayX = Mathf.Clamp01(1f - dy * 7f) * (1f - dx);
                    float rayY = Mathf.Clamp01(1f - dx * 7f) * (1f - dy);
                    float alpha = Mathf.Clamp01(Mathf.Max(glow * glow * 2f, Mathf.Max(rayX, rayY)));
                    pixels[y * Size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);

            _sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size, 0, SpriteMeshType.FullRect);
            _sprite.name = texture.name;
            _sprite.hideFlags = HideFlags.DontSave;
            return _sprite;
        }
    }
}
