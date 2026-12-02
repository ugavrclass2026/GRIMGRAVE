using Grimgrave.Visuals;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// Paints the war map: aged parchment, an inked outline of the field and its paths, and hatched forest.
    /// </summary>
    public static class ParchmentTexture
    {
        private const int Size = 512;

        /// <param name="extent">Half the width of the area the map covers, in field metres.</param>
        public static Texture2D Generate(float extent)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "War Map", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[Size * Size];
            Color ink = new Color(0.22f, 0.13f, 0.08f);
            Color forestInk = new Color(0.32f, 0.26f, 0.16f);

            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float fx = (x / (float)(Size - 1) * 2f - 1f) * extent;
                float fz = (y / (float)(Size - 1) * 2f - 1f) * extent;

                float grain = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.6f + Mathf.PerlinNoise(x * 0.21f + 9f, y * 0.21f) * 0.4f;
                Color color = Color.Lerp(Palette.Parchment * 0.82f, Palette.Parchment * 1.05f, grain);

                // Darkened, burnt-looking margins.
                float edge = Mathf.Max(Mathf.Abs(fx), Mathf.Abs(fz)) / extent;
                color = Color.Lerp(color, new Color(0.35f, 0.24f, 0.14f), Mathf.Pow(Mathf.Clamp01((edge - 0.82f) / 0.18f), 1.5f) * 0.85f);

                float edgeDistance = Mathf.Max(Mathf.Abs(fx), Mathf.Abs(fz));
                if (edgeDistance > FieldLayout.HalfSize + 0.5f)
                {
                    float trees = Mathf.PerlinNoise(fx * 0.35f, fz * 0.35f);
                    float hatch = Mathf.Repeat((fx + fz) * 0.9f, 1f) < 0.25f ? 1f : 0f;
                    color = Color.Lerp(color, forestInk, 0.25f + hatch * 0.2f + (trees > 0.55f ? 0.25f : 0f));
                }

                // Field boundary line.
                if (Mathf.Abs(edgeDistance - FieldLayout.HalfSize) < 0.25f) color = Color.Lerp(color, ink, 0.85f);

                // Faint survey grid every ten metres inside the field.
                if (edgeDistance < FieldLayout.HalfSize &&
                    (Mathf.Abs(Mathf.Repeat(fx + 5f, 10f) - 5f) > 4.9f || Mathf.Abs(Mathf.Repeat(fz + 5f, 10f) - 5f) > 4.9f))
                    color = Color.Lerp(color, ink, 0.18f);

                // Paths.
                float cross = Mathf.Min(Mathf.Abs(fx), Mathf.Abs(fz));
                float ring = Mathf.Abs(Mathf.Sqrt(fx * fx + fz * fz) - 7f);
                if ((cross < 1.6f || ring < 1f) && edgeDistance < FieldLayout.HalfSize)
                    color = Color.Lerp(color, new Color(0.55f, 0.42f, 0.28f), 0.5f);

                color.a = 1f;
                pixels[y * Size + x] = color;
            }

            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
