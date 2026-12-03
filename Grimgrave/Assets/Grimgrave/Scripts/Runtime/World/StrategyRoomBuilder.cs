using System;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.World
{
    /// <summary>
    /// Generates the commander's war room: a candlelit stone chamber with a hearth, bookshelves and a moonlit
    /// window, each piece a separate object. The war table is built by <see cref="Commander.WarTable"/>.
    /// </summary>
    public static class StrategyRoomBuilder
    {
        private const float HalfWidth = 3.6f;
        private const float Height = 4.6f;

        /// <param name="hearth">Where the fire burns, for the crackling sound.</param>
        public static GameObject Build(Transform parent, Vector3 position, out Transform hearth)
        {
            var room = VisualFactory.CreateEmpty("Strategy Room", parent, Layers.Commander);
            room.transform.position = position;
            var random = new System.Random(77);
            var t = room.transform;

            Part(t, "Floor", b =>
            {
                for (int i = 0; i < 18; i++)
                {
                    float x = -HalfWidth + (i + 0.5f) * (HalfWidth * 2f / 18f);
                    float shade = 0.85f + (float)random.NextDouble() * 0.3f;
                    b.Box(new Vector3(x, -0.05f, 0f), new Vector3(HalfWidth * 2f / 18f - 0.01f, 0.1f, HalfWidth * 2f), Palette.WoodDark * shade);
                }
            });
            Part(t, "Rug", b =>
            {
                b.Box(new Vector3(0f, 0.005f, 0f), new Vector3(3.2f, 0.01f, 2.6f), Palette.Crimson * 0.7f);
                b.Box(new Vector3(0f, 0.006f, 0f), new Vector3(2.9f, 0.01f, 2.3f), Palette.Velvet);
            }).transform.localPosition = new Vector3(0f, 0f, 0.2f);

            string[] wallNames = { "Wall (Window)", "Wall (Shelves)", "Wall (Back)", "Wall (Hearth)" };
            for (int side = 0; side < 4; side++)
            {
                var wall = Part(t, wallNames[side], b =>
                {
                    for (int course = 0; course < 9; course++)
                    {
                        float y = course * 0.52f + 0.26f;
                        float offset = course % 2 == 0 ? 0f : 0.45f;
                        for (float x = -HalfWidth - offset; x < HalfWidth; x += 0.9f)
                        {
                            float shade = 0.8f + (float)random.NextDouble() * 0.35f;
                            b.Box(new Vector3(x + 0.45f, y, 0f), new Vector3(0.88f, 0.5f, 0.3f), Palette.Stone * shade);
                        }
                    }
                });
                wall.transform.localRotation = Quaternion.Euler(0f, side * 90f, 0f);
                wall.transform.localPosition = wall.transform.localRotation * new Vector3(0f, 0f, HalfWidth + 0.15f);
            }

            Part(t, "Ceiling", b =>
            {
                b.Box(new Vector3(0f, Height + 0.1f, 0f), new Vector3(HalfWidth * 2.2f, 0.2f, HalfWidth * 2.2f), Palette.WoodDark * 0.6f);
                for (int i = -2; i <= 2; i++)
                    b.Box(new Vector3(i * 1.5f, Height - 0.15f, 0f), new Vector3(0.25f, 0.3f, HalfWidth * 2f), Palette.WoodDark);
            });

            hearth = Fireplace(t);
            foreach (float z in new[] { -1.6f, 1.6f })
            {
                var shelf = Part(t, "Bookshelf", b => Bookshelf(b, random));
                shelf.transform.localPosition = new Vector3(HalfWidth - 0.25f, 0f, z);
                shelf.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            }
            Part(t, "Window", Window).transform.localPosition = new Vector3(0f, 0f, HalfWidth - 0.02f);
            foreach (float x in new[] { -1.9f, 1.9f })
                Part(t, "Banner", Banner).transform.localPosition = new Vector3(x, 0f, HalfWidth - 0.05f);
            Chandelier(t);
            return room;
        }

        private static GameObject Part(Transform parent, string name, Action<MeshBuilder> build)
        {
            var builder = new MeshBuilder();
            build(builder);
            return VisualFactory.CreateMesh(name, builder.Build($"Room.{name}"), parent, null, Layers.Commander);
        }

        private static Transform Fireplace(Transform room)
        {
            var fireplace = Part(room, "Fireplace", b =>
            {
                b.Box(new Vector3(0f, 0.75f, 0f), new Vector3(2.2f, 1.5f, 0.6f), Palette.StoneDark);
                b.Box(new Vector3(0f, 0.5f, -0.05f), new Vector3(1.3f, 1.0f, 0.55f), new Color(0.03f, 0.02f, 0.02f));
                b.Box(new Vector3(0f, 1.55f, -0.1f), new Vector3(2.5f, 0.12f, 0.75f), Palette.StoneLight);
                b.Box(new Vector3(0f, 2.9f, 0.1f), new Vector3(1.6f, 2.6f, 0.4f), Palette.Stone);
                b.Beam(new Vector3(-0.35f, 0.1f, -0.2f), new Vector3(0.35f, 0.15f, -0.1f), 0.07f, 0.07f, 5, Palette.WoodDark);
                b.Beam(new Vector3(-0.3f, 0.12f, -0.05f), new Vector3(0.3f, 0.1f, -0.25f), 0.06f, 0.06f, 5, Palette.WoodDark);
                b.Sphere(new Vector3(0f, 0.12f, -0.15f), new Vector3(0.4f, 0.06f, 0.2f), 2, 6, Palette.Ember, 2f);
                b.Sphere(new Vector3(0f, 1.95f, -0.1f), new Vector3(0.12f, 0.14f, 0.13f), 3, 6, Palette.Bone);
            });
            fireplace.transform.localPosition = new Vector3(-HalfWidth + 0.35f, 0f, 0.4f);
            // The fireplace is modelled facing -Z; turn it to face into the room.
            fireplace.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

            var hearth = VisualFactory.CreateEmpty("Hearth", fireplace.transform, Layers.Commander).transform;
            hearth.localPosition = new Vector3(0f, 0.12f, -0.08f);
            Effects.CreateFire(hearth, Vector3.zero, 0.95f, Layers.Commander, smoke: true, autoPlay: true);

            var light = new GameObject("Hearth Light") { layer = Layers.Commander }.AddComponent<Light>();
            light.transform.SetParent(hearth, false);
            light.transform.localPosition = new Vector3(0f, 0.5f, -0.7f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.25f);
            light.range = 7f;
            light.intensity = 2.4f;
            light.gameObject.AddComponent<LightFlicker>();
            return hearth;
        }

        private static void Bookshelf(MeshBuilder b, System.Random random)
        {
            Color[] covers = { Palette.Crimson, Palette.Velvet, Palette.Moss, Palette.Rust, Palette.Slate, Palette.Parchment * 0.6f };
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
                    b.Box(new Vector3(x + width * 0.5f, y + 0.025f + height * 0.5f, -0.12f), new Vector3(width, height, 0.3f),
                        covers[random.Next(covers.Length)] * (0.7f + (float)random.NextDouble() * 0.4f));
                    x += width + 0.005f;
                }
            }
        }

        private static void Window(MeshBuilder b)
        {
            b.PointedArch(new Vector3(0f, 1.6f, 0f), 1.4f, 2.4f, 0.05f, new Color(0.25f, 0.35f, 0.6f), 0.55f);
            b.Box(new Vector3(0f, 2.6f, -0.04f), new Vector3(0.06f, 2.0f, 0.04f), Palette.Iron);
            for (int i = 0; i < 4; i++)
                b.Box(new Vector3(0f, 1.9f + i * 0.5f, -0.04f), new Vector3(1.4f, 0.04f, 0.04f), Palette.Iron);
            b.Box(new Vector3(0f, 1.55f, -0.15f), new Vector3(1.6f, 0.1f, 0.35f), Palette.StoneLight);
        }

        private static void Banner(MeshBuilder b)
        {
            b.Box(new Vector3(0f, 3.75f, 0f), new Vector3(0.9f, 0.05f, 0.05f), Palette.Iron);
            b.Box(new Vector3(0f, 2.75f, -0.02f), new Vector3(0.8f, 2f, 0.02f), Palette.Crimson);
            b.Triangle(new Vector3(-0.4f, 1.75f, -0.02f), new Vector3(0.4f, 1.75f, -0.02f), new Vector3(0f, 1.45f, -0.02f), Vector3.back, Palette.Crimson);
            b.Sphere(new Vector3(0f, 2.95f, -0.04f), new Vector3(0.18f, 0.2f, 0.02f), 3, 6, Palette.Gold, 0.3f);
        }

        private static void Chandelier(Transform room)
        {
            var chandelier = Part(room, "Chandelier", b =>
            {
                b.Beam(Vector3.zero, new Vector3(0f, Height - 3.3f, 0f), 0.02f, 0.02f, 4, Palette.Iron);
                b.Torus(Vector3.zero, 0.7f, 0.035f, 16, 4, Palette.Iron);
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * 60f * Mathf.Deg2Rad;
                    b.Cylinder(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.7f, 0.03f, 0.03f, 0.14f, 6, Palette.Bone);
                }
            });
            chandelier.transform.localPosition = new Vector3(0f, 3.3f, 0.2f);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f * Mathf.Deg2Rad;
                Effects.CreateCandleFlame(chandelier.transform, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.7f + Vector3.up * 0.17f, Layers.Commander);
            }
            var light = new GameObject("Chandelier Light") { layer = Layers.Commander }.AddComponent<Light>();
            light.transform.SetParent(chandelier.transform, false);
            light.transform.localPosition = Vector3.down * 0.2f;
            light.type = LightType.Point;
            light.color = Palette.Candle;
            light.range = 6f;
            light.intensity = 1.3f;
            light.gameObject.AddComponent<LightFlicker>();
        }
    }
}
