using UnityEngine;

namespace Grimgrave.EditorTools
{
    /// <summary>Generates the few textures the game uses: surface grain and particle sprites.</summary>
    public static class TextureGenerator
    {
        /// <summary>Seamless fractal value noise, centred on mid-grey, for the triplanar surface grain.</summary>
        public static Texture2D TileableNoise(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float value = 0f, amplitude = 0.5f, total = 0f;
                for (int octave = 0; octave < 5; octave++)
                {
                    int period = 4 << octave;
                    value += ValueNoise(x / (float)size * period, y / (float)size * period, period, octave) * amplitude;
                    total += amplitude;
                    amplitude *= 0.5f;
                }
                float v = Mathf.Clamp01(0.5f + (value / total - 0.5f) * 1.6f);
                pixels[y * size + x] = new Color(v, v, v, 1f);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0, y0, period, seed), b = Hash(x0 + 1, y0, period, seed);
            float c = Hash(x0, y0 + 1, period, seed), d = Hash(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        /// <summary>A white disc with a soft falloff, for glows, sparks and flames.</summary>
        public static Texture2D SoftCircle(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            texture.Apply();
            return texture;
        }

        /// <summary>A billowy, uneven puff for smoke, dust and fog.</summary>
        public static Texture2D SmokePuff(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float billow = Mathf.PerlinNoise(x * 0.06f + 3f, y * 0.06f + 7f) * 0.6f + Mathf.PerlinNoise(x * 0.15f, y * 0.15f) * 0.4f;
                float alpha = Mathf.Clamp01((1f - d) * 1.4f) * Mathf.Lerp(0.4f, 1f, billow);
                alpha = Mathf.SmoothStep(0f, 1f, alpha);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            texture.Apply();
            return texture;
        }
    }
}
