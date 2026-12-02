using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.World
{
    /// <summary>
    /// The commander's war room: a candlelit stone chamber with a hearth, bookshelves and a moonlit window.
    /// The war table itself is built separately so it can follow the player's real table.
    /// </summary>
    public static class StrategyRoomBuilder
    {
        private const float HalfWidth = 3.6f;
        private const float Height = 4.6f;

        public static void Build(Transform root)
        {
            var room = VisualFactory.CreateEmpty("Strategy Room", root, Layers.Commander).transform;
            var b = new MeshBuilder();
            var random = new System.Random(77);

            // Floor boards.
            for (int i = 0; i < 18; i++)
            {
                float x = -HalfWidth + (i + 0.5f) * (HalfWidth * 2f / 18f);
                float shade = 0.85f + (float)random.NextDouble() * 0.3f;
                b.Box(new Vector3(x, -0.05f, 0f), new Vector3(HalfWidth * 2f / 18f - 0.01f, 0.1f, HalfWidth * 2f), Palette.WoodDark * shade);
            }
            b.Box(new Vector3(0f, 0.005f, 0.2f), new Vector3(3.2f, 0.01f, 2.6f), Palette.Crimson * 0.7f);
            b.Box(new Vector3(0f, 0.006f, 0.2f), new Vector3(2.9f, 0.01f, 2.3f), Palette.Velvet);

            // Stone walls in courses.
            for (int side = 0; side < 4; side++)
            {
                b.Push(Vector3.zero, Quaternion.Euler(0f, side * 90f, 0f));
                for (int course = 0; course < 9; course++)
                {
                    float y = course * 0.52f + 0.26f;
                    float offset = course % 2 == 0 ? 0f : 0.45f;
                    for (float x = -HalfWidth - offset; x < HalfWidth; x += 0.9f)
                    {
                        float shade = 0.8f + (float)random.NextDouble() * 0.35f;
                        b.Box(new Vector3(x + 0.45f, y, HalfWidth + 0.15f), new Vector3(0.88f, 0.5f, 0.3f), Palette.Stone * shade);
                    }
                }
                b.Pop();
            }

            // Ceiling and beams.
            b.Box(new Vector3(0f, Height + 0.1f, 0f), new Vector3(HalfWidth * 2.2f, 0.2f, HalfWidth * 2.2f), Palette.WoodDark * 0.6f);
            for (int i = -2; i <= 2; i++)
                b.Box(new Vector3(i * 1.5f, Height - 0.15f, 0f), new Vector3(0.25f, 0.3f, HalfWidth * 2f), Palette.WoodDark);

            Fireplace(b, room);
            Bookshelves(b, random);
            Window(b);
            Banners(b);
            Chandelier(b, room);

            VisualFactory.CreateMesh("Room", b.Build("Strategy Room"), room, null, Layers.Commander);
        }

        private static void Fireplace(MeshBuilder b, Transform room)
        {
            // Against the left wall (-X).
            b.Push(new Vector3(-HalfWidth + 0.35f, 0f, 0.4f), Quaternion.Euler(0f, 90f, 0f));
            b.Box(new Vector3(0f, 0.75f, 0f), new Vector3(2.2f, 1.5f, 0.6f), Palette.StoneDark);
            b.Box(new Vector3(0f, 0.5f, -0.05f), new Vector3(1.3f, 1.0f, 0.55f), new Color(0.03f, 0.02f, 0.02f));
            b.Box(new Vector3(0f, 1.55f, -0.1f), new Vector3(2.5f, 0.12f, 0.75f), Palette.StoneLight);
            b.Box(new Vector3(0f, 2.9f, 0.1f), new Vector3(1.6f, 2.6f, 0.4f), Palette.Stone);
            b.Beam(new Vector3(-0.35f, 0.1f, -0.2f), new Vector3(0.35f, 0.15f, -0.1f), 0.07f, 0.07f, 5, Palette.WoodDark);
            b.Beam(new Vector3(-0.3f, 0.12f, -0.05f), new Vector3(0.3f, 0.1f, -0.25f), 0.06f, 0.06f, 5, Palette.WoodDark);
            b.Sphere(new Vector3(0f, 0.12f, -0.15f), new Vector3(0.4f, 0.06f, 0.2f), 2, 6, Palette.Ember, 2f);
            b.Sphere(new Vector3(0f, 1.95f, -0.1f), new Vector3(0.12f, 0.14f, 0.13f), 3, 6, Palette.Bone);
            b.Pop();

            Vector3 hearth = new Vector3(-HalfWidth + 0.5f, 0.3f, 0.4f);
            var flames = Effects.CreateAttached(EffectKind.Flame, room, hearth, Layers.Commander);
            var shape = flames.shape;
            shape.radius = 0.35f;
            flames.Play();
            var embers = Effects.CreateAttached(EffectKind.Embers, room, hearth + Vector3.up * 0.2f, Layers.Commander);
            embers.Play();

            AddLight(room, hearth + new Vector3(0.6f, 0.5f, 0f), new Color(1f, 0.55f, 0.25f), 7f, 2.4f);
        }

        private static void Bookshelves(MeshBuilder b, System.Random random)
        {
            // Against the right wall (+X).
            foreach (float z in new[] { -1.6f, 1.6f })
            {
                b.Push(new Vector3(HalfWidth - 0.25f, 0f, z), Quaternion.Euler(0f, -90f, 0f));
                b.Box(new Vector3(0f, 1.3f, 0.1f), new Vector3(1.8f, 2.6f, 0.1f), Palette.WoodDark);
                b.Box(new Vector3(-0.88f, 1.3f, -0.1f), new Vector3(0.06f, 2.6f, 0.45f), Palette.Wood);
                b.Box(new Vector3(0.88f, 1.3f, -0.1f), new Vector3(0.06f, 2.6f, 0.45f), Palette.Wood);
                for (int shelf = 0; shelf < 5; shelf++)
                {
                    float y = 0.1f + shelf * 0.6f;
                    b.Box(new Vector3(0f, y, -0.1f), new Vector3(1.75f, 0.05f, 0.42f), Palette.Wood);
                    if (shelf == 4) continue;
                    float x = -0.8f;
                    while (x < 0.78f)
                    {
                        float width = 0.04f + (float)random.NextDouble() * 0.05f;
                        float height = 0.3f + (float)random.NextDouble() * 0.2f;
                        Color[] covers = { Palette.Crimson, Palette.Velvet, Palette.Moss, Palette.Rust, Palette.Slate, Palette.Parchment * 0.6f };
                        b.Box(new Vector3(x + width * 0.5f, y + 0.025f + height * 0.5f, -0.12f), new Vector3(width, height, 0.3f),
                            covers[random.Next(covers.Length)] * (0.7f + (float)random.NextDouble() * 0.4f));
                        x += width + 0.005f;
                    }
                }
                b.Pop();
            }
        }

        private static void Window(MeshBuilder b)
        {
            // In the far wall (+Z), looking out onto the moon.
            b.Push(new Vector3(0f, 0f, HalfWidth - 0.02f));
            b.PointedArch(new Vector3(0f, 1.6f, 0f), 1.4f, 2.4f, 0.05f, new Color(0.25f, 0.35f, 0.6f), 0.55f);
            b.Box(new Vector3(0f, 2.6f, -0.04f), new Vector3(0.06f, 2.0f, 0.04f), Palette.Iron);
            for (int i = 0; i < 4; i++)
                b.Box(new Vector3(0f, 1.9f + i * 0.5f, -0.04f), new Vector3(1.4f, 0.04f, 0.04f), Palette.Iron);
            b.Box(new Vector3(0f, 1.55f, -0.15f), new Vector3(1.6f, 0.1f, 0.35f), Palette.StoneLight);
            b.Pop();
        }

        private static void Banners(MeshBuilder b)
        {
            foreach (float x in new[] { -1.9f, 1.9f })
            {
                b.Push(new Vector3(x, 0f, HalfWidth - 0.05f));
                b.Box(new Vector3(0f, 3.75f, 0f), new Vector3(0.9f, 0.05f, 0.05f), Palette.Iron);
                b.Box(new Vector3(0f, 2.75f, -0.02f), new Vector3(0.8f, 2f, 0.02f), Palette.Crimson);
                b.Triangle(new Vector3(-0.4f, 1.75f, -0.02f), new Vector3(0.4f, 1.75f, -0.02f), new Vector3(0f, 1.45f, -0.02f), Vector3.back, Palette.Crimson);
                b.Sphere(new Vector3(0f, 2.95f, -0.04f), new Vector3(0.18f, 0.2f, 0.02f), 3, 6, Palette.Gold, 0.3f);
                b.Pop();
            }
        }

        private static void Chandelier(MeshBuilder b, Transform room)
        {
            Vector3 center = new Vector3(0f, 3.3f, 0.2f);
            b.Beam(center, new Vector3(0f, Height, 0.2f), 0.02f, 0.02f, 4, Palette.Iron);
            b.Torus(center, 0.7f, 0.035f, 16, 4, Palette.Iron);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f * Mathf.Deg2Rad;
                Vector3 p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.7f;
                b.Cylinder(p, 0.03f, 0.03f, 0.14f, 6, Palette.Bone);
                var flame = Effects.CreateAttached(EffectKind.CandleFlame, room, p + Vector3.up * 0.17f, Layers.Commander);
                flame.Play();
            }
            AddLight(room, center + Vector3.down * 0.2f, Palette.Candle, 6f, 1.3f);
        }

        private static void AddLight(Transform parent, Vector3 localPosition, Color color, float range, float intensity)
        {
            var go = new GameObject("Room Light") { layer = Layers.Commander };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            go.AddComponent<LightFlicker>();
        }
    }
}
