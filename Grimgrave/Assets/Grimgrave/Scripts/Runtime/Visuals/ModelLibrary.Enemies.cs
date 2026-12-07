using System.Collections.Generic;
using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Visuals
{
    /// <summary>How a model part moves during procedural animation.</summary>
    public enum PartRole
    {
        Body,
        Head,
        ArmLeft,
        ArmRight,
        LegLeft,
        LegRight,
        WingLeft,
        WingRight,
        /// <summary>Spider legs that move in phase.</summary>
        LegsA,
        /// <summary>Spider legs that move in opposite phase.</summary>
        LegsB
    }

    public readonly struct ModelPart
    {
        public readonly Mesh Mesh;
        /// <summary>Pivot in model space. The mesh is authored relative to this point.</summary>
        public readonly Vector3 Pivot;
        public readonly PartRole Role;

        public ModelPart(Mesh mesh, Vector3 pivot, PartRole role)
        {
            Mesh = mesh;
            Pivot = pivot;
            Role = role;
        }

        /// <summary>Head, arms and wings ride on the body so they inherit its sway.</summary>
        public bool AttachesToBody => Role == PartRole.Head || Role == PartRole.ArmLeft || Role == PartRole.ArmRight ||
                                      Role == PartRole.WingLeft || Role == PartRole.WingRight;
    }

    /// <summary>An articulated enemy plus a merged copy used as a miniature on the commander's map.</summary>
    public sealed class EnemyModel
    {
        public readonly List<ModelPart> Parts = new List<ModelPart>();
        public Mesh Merged { get; private set; }

        public void Merge(string name)
        {
            var builder = new MeshBuilder();
            foreach (var part in Parts)
                builder.Append(part.Mesh, Matrix4x4.Translate(part.Pivot));
            Merged = builder.Build(name);
        }
    }

    public static partial class ModelLibrary
    {
        private static readonly Dictionary<EnemyType, EnemyModel> EnemyCache = new Dictionary<EnemyType, EnemyModel>();

        public static EnemyModel Enemy(EnemyType type)
        {
            if (EnemyCache.TryGetValue(type, out var model)) return model;
            model = new EnemyModel();
            switch (type)
            {
                case EnemyType.Shambler:
                    Humanoid(model, type, new HumanoidStyle
                    {
                        Scale = 1f, Skin = Palette.ShamblerSkin, Cloth = Palette.Rags, Eyes = Palette.Cursed,
                        Hunch = 28f, ReachForward = true
                    });
                    break;
                case EnemyType.GigaShambler:
                    Giga(model);
                    break;
                case EnemyType.Hollow:
                    Humanoid(model, type, new HumanoidStyle
                    {
                        Scale = 1.08f, Skin = Palette.HollowSteel, Cloth = new Color(0.15f, 0.15f, 0.19f),
                        Eyes = Palette.Spectral, Hunch = 4f, Armored = true
                    });
                    break;
                case EnemyType.Wraith:
                    Wraith(model);
                    break;
                case EnemyType.Spider:
                    Spider(model);
                    break;
                default:
                    Gargoyle(model);
                    break;
            }
            model.Merge($"Enemy.{type}.Merged");
            EnemyCache[type] = model;
            return model;
        }

        private static void AddPart(EnemyModel model, string name, Vector3 pivot, PartRole role, System.Action<MeshBuilder> build)
        {
            var builder = new MeshBuilder();
            build(builder);
            model.Parts.Add(new ModelPart(builder.Build(name), pivot, role));
        }

        private struct HumanoidStyle
        {
            public float Scale;
            public Color Skin;
            public Color Cloth;
            public Color Eyes;
            public float Hunch;
            public bool ReachForward;
            public bool Armored;
        }

        private static void Humanoid(EnemyModel model, EnemyType type, HumanoidStyle s)
        {
            float k = s.Scale;
            float hip = 0.92f * k;
            Color limb = s.Armored ? s.Skin : s.Cloth;

            foreach (float side in new[] { -1f, 1f })
            {
                AddPart(model, $"{type}.Leg", new Vector3(side * 0.12f * k, hip, 0), side < 0 ? PartRole.LegLeft : PartRole.LegRight, b =>
                {
                    b.Beam(Vector3.zero, new Vector3(0, -0.86f * k, 0.02f * k), 0.09f * k, 0.065f * k, 5, limb);
                    b.Box(new Vector3(0, -0.88f * k, 0.06f * k), new Vector3(0.12f, 0.07f, 0.24f) * k, s.Armored ? Palette.Iron : s.Skin * 0.7f);
                    if (s.Armored)
                        b.Box(new Vector3(0, -0.45f * k, 0.05f * k), new Vector3(0.14f, 0.16f, 0.1f) * k, Palette.HollowSteel);
                });
            }

            AddPart(model, $"{type}.Body", new Vector3(0, hip, 0), PartRole.Body, b =>
            {
                b.Box(new Vector3(0, 0.08f * k, 0), new Vector3(0.36f, 0.22f, 0.22f) * k, s.Cloth);
                b.Push(new Vector3(0, 0.12f * k, 0), Quaternion.Euler(s.Hunch, 0, 0));
                if (s.Armored)
                {
                    b.Box(new Vector3(0, 0.3f * k, 0), new Vector3(0.46f, 0.52f, 0.28f) * k, s.Skin);
                    b.Box(new Vector3(0, 0.36f * k, 0.13f * k), new Vector3(0.3f, 0.32f, 0.06f) * k, Palette.StoneLight * 0.8f);
                    b.Box(new Vector3(0, 0.08f * k, 0), new Vector3(0.48f, 0.12f, 0.3f) * k, Palette.Iron);
                }
                else
                {
                    b.Box(new Vector3(0, 0.3f * k, 0), new Vector3(0.42f, 0.5f, 0.24f) * k, s.Cloth);
                    b.Box(new Vector3(0.08f * k, 0.22f * k, 0.12f * k), new Vector3(0.12f, 0.2f, 0.02f) * k, s.Skin);
                    b.Box(new Vector3(0, 0.58f * k, 0), new Vector3(0.12f, 0.1f, 0.12f) * k, s.Skin);
                }
                b.Pop();
            });

            Vector3 headPivot = new Vector3(0, hip + 0.72f * k, Mathf.Sin(s.Hunch * Mathf.Deg2Rad) * 0.62f * k);
            AddPart(model, $"{type}.Head", headPivot, PartRole.Head, b =>
            {
                if (s.Armored)
                {
                    b.Box(new Vector3(0, 0.02f * k, 0), new Vector3(0.24f, 0.28f, 0.26f) * k, s.Skin);
                    b.Cone(new Vector3(0, 0.16f * k, 0), 0.17f * k, 0.12f * k, 4, s.Skin, angleOffset: 45f);
                    b.Box(new Vector3(0, 0.02f * k, 0.13f * k), new Vector3(0.17f, 0.03f, 0.02f) * k, s.Eyes, 3f);
                    b.Beam(new Vector3(0, 0.22f * k, 0), new Vector3(0, 0.3f * k, -0.25f * k), 0.03f * k, 0.01f * k, 4, Palette.Crimson);
                }
                else
                {
                    b.Sphere(Vector3.zero, new Vector3(0.13f, 0.15f, 0.14f) * k, 3, 6, s.Skin);
                    b.Box(new Vector3(0, -0.11f * k, 0.06f * k), new Vector3(0.12f, 0.05f, 0.1f) * k, Quaternion.Euler(20, 0, 0), s.Skin * 0.8f);
                    b.Box(new Vector3(-0.05f * k, 0.02f * k, 0.12f * k), new Vector3(0.035f, 0.03f, 0.02f) * k, s.Eyes, 3f);
                    b.Box(new Vector3(0.05f * k, 0.02f * k, 0.12f * k), new Vector3(0.035f, 0.03f, 0.02f) * k, s.Eyes, 3f);
                }
            });

            float shoulderY = hip + 0.55f * k;
            float shoulderZ = Mathf.Sin(s.Hunch * Mathf.Deg2Rad) * 0.45f * k;
            foreach (float side in new[] { -1f, 1f })
            {
                PartRole role = side < 0 ? PartRole.ArmLeft : PartRole.ArmRight;
                AddPart(model, $"{type}.Arm", new Vector3(side * 0.27f * k, shoulderY, shoulderZ), role, b =>
                {
                    Vector3 hand = s.ReachForward
                        ? new Vector3(side * 0.03f, -0.12f, 0.55f) * k
                        : new Vector3(side * 0.06f, -0.6f, 0.08f) * k;
                    b.Beam(Vector3.zero, hand, 0.065f * k, 0.05f * k, 5, s.Armored ? s.Skin : s.Skin);
                    b.Box(hand, new Vector3(0.08f, 0.08f, 0.1f) * k, s.Armored ? Palette.Iron : s.Skin * 0.85f);
                    if (s.Armored)
                    {
                        b.Sphere(Vector3.zero, new Vector3(0.14f, 0.11f, 0.14f) * k, 2, 6, s.Skin);
                        if (side > 0)
                        {
                            b.Box(hand + new Vector3(0, -0.05f, 0.08f) * k, new Vector3(0.22f, 0.04f, 0.05f) * k, Palette.Iron);
                            b.Box(hand + new Vector3(0, -0.05f, 0.65f) * k, new Vector3(0.07f, 0.03f, 1.1f) * k, Palette.StoneLight);
                        }
                    }
                });
            }
        }

        /// <summary>
        /// The giga shambler: a hunched, gut-heavy brute on stumpy legs, with a spiked hump, a small tusked head
        /// sunk between its shoulders and long arms whose shackled fists nearly drag on the ground.
        /// </summary>
        private static void Giga(EnemyModel model)
        {
            const float k = 1.55f;
            const float hunch = 30f;
            float hip = 1.02f * k;
            Color skin = new Color(0.33f, 0.38f, 0.3f);
            Color dark = skin * 0.72f;
            Color rot = new Color(0.3f, 0.16f, 0.13f);
            Color cloth = new Color(0.2f, 0.15f, 0.14f);

            // Where a point on the hunched upper body (relative to the waist) ends up in model space.
            Quaternion lean = Quaternion.Euler(hunch, 0, 0);
            Vector3 Upper(Vector3 local) => new Vector3(0, hip + 0.15f * k, 0) + lean * (local * k);

            foreach (float side in new[] { -1f, 1f })
            {
                AddPart(model, "GigaShambler.Leg", new Vector3(side * 0.36f * k, hip, 0), side < 0 ? PartRole.LegLeft : PartRole.LegRight, b =>
                {
                    Vector3 knee = new Vector3(side * 0.03f, -0.5f, 0.12f) * k;
                    Vector3 ankle = new Vector3(0, -0.94f, 0.02f) * k;
                    b.Beam(Vector3.zero, knee, 0.23f * k, 0.18f * k, 7, skin);
                    b.Sphere(knee, Vector3.one * 0.18f * k, 3, 6, skin);
                    b.Beam(knee, ankle, 0.18f * k, 0.14f * k, 7, dark);
                    b.Box(new Vector3(0, -0.97f * k, 0.1f * k), new Vector3(0.32f, 0.12f, 0.44f) * k, dark * 0.85f);
                    for (int toe = -1; toe <= 1; toe++)
                        b.Box(new Vector3(toe * 0.09f * k, -0.99f * k, 0.32f * k), new Vector3(0.07f, 0.06f, 0.06f) * k, Palette.Bone * 0.8f);
                });
            }

            AddPart(model, "GigaShambler.Body", new Vector3(0, hip, 0), PartRole.Body, b =>
            {
                // Waist: a rag loincloth under an iron belt.
                b.Box(new Vector3(0, 0.08f * k, 0), new Vector3(0.8f, 0.3f, 0.52f) * k, cloth);
                b.Box(new Vector3(0, -0.12f * k, 0.22f * k), new Vector3(0.42f, 0.3f, 0.06f) * k, Quaternion.Euler(-8, 0, 0), cloth * 0.85f);
                b.Box(new Vector3(0, 0.2f * k, 0), new Vector3(0.84f, 0.08f, 0.56f) * k, Palette.Iron);

                b.Push(new Vector3(0, 0.15f * k, 0), lean);
                // Gut, chest and shoulders overlap into one heavy mass, with a hump behind.
                b.Sphere(new Vector3(0, 0.36f, 0.14f) * k, new Vector3(0.6f, 0.5f, 0.52f) * k, 5, 9, skin);
                b.Sphere(new Vector3(0, 0.84f, 0.02f) * k, new Vector3(0.8f, 0.42f, 0.5f) * k, 5, 9, skin);
                b.Sphere(new Vector3(0, 0.95f, -0.24f) * k, new Vector3(0.5f, 0.36f, 0.36f) * k, 4, 8, dark);
                // A festering wound bulging from the gut.
                b.Sphere(new Vector3(0.18f, 0.42f, 0.58f) * k, new Vector3(0.2f, 0.16f, 0.12f) * k, 3, 7, rot);
                b.Sphere(new Vector3(0.2f, 0.43f, 0.66f) * k, new Vector3(0.07f, 0.05f, 0.05f) * k, 2, 6, Palette.Crimson, 0.6f);
                // Bone spikes bursting from the hump.
                for (int i = -1; i <= 1; i++)
                {
                    b.Push(new Vector3(i * 0.2f, 1.08f - Mathf.Abs(i) * 0.06f, -0.3f) * k, Quaternion.Euler(-55f, i * 18f, i * -14f));
                    b.Cone(Vector3.zero, 0.07f * k, (0.34f - Mathf.Abs(i) * 0.08f) * k, 5, Palette.Bone);
                    b.Pop();
                }
                b.Pop();
            });

            AddPart(model, "GigaShambler.Head", Upper(new Vector3(0, 0.98f, 0.6f)), PartRole.Head, b =>
            {
                b.Sphere(Vector3.zero, new Vector3(0.2f, 0.2f, 0.22f) * k, 4, 8, skin);
                b.Box(new Vector3(0, 0.08f, 0.15f) * k, new Vector3(0.34f, 0.07f, 0.12f) * k, dark);
                b.Box(new Vector3(0, -0.14f, 0.07f) * k, new Vector3(0.34f, 0.14f, 0.3f) * k, Quaternion.Euler(10, 0, 0), dark);
                foreach (float side in new[] { -1f, 1f })
                {
                    b.Box(new Vector3(side * 0.08f, 0.03f, 0.2f) * k, new Vector3(0.075f, 0.05f, 0.03f) * k, Palette.Ember, 3.5f);
                    b.Cone(new Vector3(side * 0.12f, -0.08f, 0.2f) * k, 0.03f * k, 0.11f * k, 4, Palette.Bone);
                }
            });

            foreach (float side in new[] { -1f, 1f })
            {
                PartRole role = side < 0 ? PartRole.ArmLeft : PartRole.ArmRight;
                AddPart(model, "GigaShambler.Arm", Upper(new Vector3(side * 0.7f, 0.86f, 0.05f)), role, b =>
                {
                    Vector3 elbow = new Vector3(side * 0.1f, -0.72f, 0.06f) * k;
                    Vector3 wrist = new Vector3(side * 0.04f, -1.36f, 0.26f) * k;
                    Vector3 fist = new Vector3(side * 0.03f, -1.52f, 0.3f) * k;
                    b.Sphere(Vector3.zero, new Vector3(0.27f, 0.25f, 0.27f) * k, 4, 7, skin);
                    b.Beam(Vector3.zero, elbow, 0.2f * k, 0.15f * k, 7, skin);
                    b.Sphere(elbow, Vector3.one * 0.15f * k, 3, 6, skin);
                    b.Beam(elbow, wrist, 0.17f * k, 0.14f * k, 7, skin);
                    b.Torus(Vector3.Lerp(elbow, wrist, 0.82f), 0.16f * k, 0.04f * k, 10, 4, Palette.Iron);
                    b.Sphere(fist, new Vector3(0.22f, 0.19f, 0.23f) * k, 4, 7, dark);
                    for (int knuckle = -1; knuckle <= 1; knuckle++)
                        b.Box(fist + new Vector3(knuckle * 0.09f, -0.04f, 0.17f) * k, new Vector3(0.08f, 0.08f, 0.08f) * k, dark * 0.85f);
                });
            }
        }

        private static void Wraith(EnemyModel model)
        {
            AddPart(model, "Wraith.Body", new Vector3(0, 0.2f, 0), PartRole.Body, b =>
            {
                b.Cylinder(Vector3.zero, 0.42f, 0.14f, 1.35f, 7, Palette.WraithCloth);
                var rng = new Rng(77);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 40f * Mathf.Deg2Rad;
                    Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.4f;
                    b.Triangle(p + Vector3.up * 0.15f, p * 1.05f + Vector3.down * rng.Range(0.25f, 0.5f), p * 0.8f + Vector3.up * 0.15f + Vector3.Cross(p, Vector3.up) * 0.4f,
                        p, Palette.WraithCloth);
                }
                b.Box(new Vector3(0, 0.95f, 0.05f), new Vector3(0.5f, 0.12f, 0.3f), Palette.WraithCloth);
            });
            AddPart(model, "Wraith.Head", new Vector3(0, 1.65f, 0.05f), PartRole.Head, b =>
            {
                b.Sphere(Vector3.zero, new Vector3(0.19f, 0.23f, 0.2f), 3, 6, Palette.WraithCloth);
                b.Box(new Vector3(0, -0.02f, 0.13f), new Vector3(0.2f, 0.22f, 0.08f), new Color(0.01f, 0.01f, 0.02f));
                b.Box(new Vector3(-0.05f, 0.0f, 0.18f), new Vector3(0.04f, 0.025f, 0.02f), Palette.Spectral, 4f);
                b.Box(new Vector3(0.05f, 0.0f, 0.18f), new Vector3(0.04f, 0.025f, 0.02f), Palette.Spectral, 4f);
            });
            foreach (float side in new[] { -1f, 1f })
            {
                AddPart(model, "Wraith.Arm", new Vector3(side * 0.24f, 1.32f, 0.05f), side < 0 ? PartRole.ArmLeft : PartRole.ArmRight, b =>
                {
                    b.Beam(Vector3.zero, new Vector3(side * 0.1f, -0.15f, 0.55f), 0.08f, 0.05f, 4, Palette.WraithCloth);
                    for (int f = 0; f < 3; f++)
                        b.Beam(new Vector3(side * 0.1f, -0.15f, 0.55f), new Vector3(side * (0.05f + f * 0.05f), -0.25f, 0.75f), 0.012f, 0.004f, 3, Palette.Bone);
                });
            }
        }

        private static void Spider(EnemyModel model)
        {
            AddPart(model, "Spider.Body", new Vector3(0, 0.32f, 0), PartRole.Body, b =>
            {
                b.Sphere(new Vector3(0, 0.06f, -0.28f), new Vector3(0.26f, 0.22f, 0.32f), 3, 7, Palette.SpiderBody);
                b.Box(new Vector3(0, 0.2f, -0.3f), new Vector3(0.12f, 0.02f, 0.25f), Palette.Blood, 0.6f);
                b.Sphere(new Vector3(0, 0, 0.08f), new Vector3(0.15f, 0.12f, 0.16f), 3, 6, Palette.SpiderBody);
                for (int i = 0; i < 4; i++)
                    b.Box(new Vector3(-0.06f + i * 0.04f, 0.05f + (i % 2) * 0.03f, 0.22f), new Vector3(0.025f, 0.025f, 0.02f), Palette.Blood, 4f);
                b.Beam(new Vector3(0.04f, -0.04f, 0.2f), new Vector3(0.03f, -0.14f, 0.27f), 0.02f, 0f, 3, Palette.Bone);
                b.Beam(new Vector3(-0.04f, -0.04f, 0.2f), new Vector3(-0.03f, -0.14f, 0.27f), 0.02f, 0f, 3, Palette.Bone);
            });

            for (int i = 0; i < 8; i++)
            {
                float side = i < 4 ? -1f : 1f;
                int index = i % 4;
                PartRole role = (index + (side > 0 ? 1 : 0)) % 2 == 0 ? PartRole.LegsA : PartRole.LegsB;
                float yaw = (-50f + index * 33f) * side;
                Vector3 pivot = new Vector3(side * 0.1f, 0.32f, 0.06f - index * 0.05f);
                AddPart(model, "Spider.Leg", pivot, role, b =>
                {
                    Vector3 outward = Quaternion.Euler(0, yaw, 0) * new Vector3(side, 0, 0);
                    Vector3 knee = outward * 0.32f + Vector3.up * 0.2f;
                    Vector3 foot = outward * 0.6f + Vector3.down * 0.32f;
                    b.Beam(Vector3.zero, knee, 0.03f, 0.025f, 4, Palette.SpiderBody);
                    b.Beam(knee, foot, 0.025f, 0.008f, 4, Palette.SpiderBody);
                });
            }
        }

        private static void Gargoyle(EnemyModel model)
        {
            Color stone = Palette.GargoyleStone;
            Color dark = stone * 0.78f;
            Color claw = Palette.Bone * 0.85f;

            foreach (float side in new[] { -1f, 1f })
            {
                // Digitigrade legs: thick thigh, backward-bent shin, long clawed foot.
                AddPart(model, "Gargoyle.Leg", new Vector3(side * 0.2f, 0.72f, -0.08f), side < 0 ? PartRole.LegLeft : PartRole.LegRight, b =>
                {
                    Vector3 knee = new Vector3(side * 0.04f, -0.28f, 0.22f);
                    Vector3 hock = new Vector3(side * 0.03f, -0.52f, -0.08f);
                    Vector3 foot = new Vector3(side * 0.03f, -0.7f, 0.06f);
                    b.Sphere(Vector3.zero, new Vector3(0.13f, 0.15f, 0.15f), 3, 7, stone);
                    b.Beam(Vector3.zero, knee, 0.12f, 0.08f, 7, stone);
                    b.Beam(knee, hock, 0.075f, 0.055f, 6, dark);
                    b.Beam(hock, foot, 0.055f, 0.045f, 6, dark);
                    for (int toe = -1; toe <= 1; toe++)
                        b.Beam(foot, foot + new Vector3(toe * 0.05f, -0.02f, 0.13f), 0.025f, 0.004f, 4, claw);
                });
            }

            AddPart(model, "Gargoyle.Body", new Vector3(0, 0.72f, 0), PartRole.Body, b =>
            {
                // A hunched, barrel-chested torso leaning forward over the hips.
                b.Sphere(new Vector3(0, 0.08f, -0.05f), new Vector3(0.22f, 0.2f, 0.2f), 4, 8, dark);
                b.Sphere(new Vector3(0, 0.36f, 0.08f), new Vector3(0.27f, 0.26f, 0.24f), 4, 9, stone);
                b.Sphere(new Vector3(0, 0.36f, 0.2f), new Vector3(0.19f, 0.2f, 0.12f), 3, 8, stone * 1.08f);
                b.Sphere(new Vector3(0, 0.5f, -0.06f), new Vector3(0.24f, 0.16f, 0.2f), 3, 8, dark);
                foreach (float side in new[] { -1f, 1f })
                    b.Sphere(new Vector3(side * 0.26f, 0.5f, 0.12f), new Vector3(0.12f, 0.11f, 0.12f), 3, 7, stone);
                for (int i = 0; i < 4; i++)
                    b.Cone(new Vector3(0, 0.6f - i * 0.12f, -0.2f - i * 0.02f), 0.035f, 0.09f, 4, dark);
                // Tail: tapering segments curling behind, ending in a barb.
                Vector3 previous = new Vector3(0, 0.0f, -0.18f);
                for (int i = 1; i <= 6; i++)
                {
                    float t = i / 6f;
                    Vector3 point = new Vector3(Mathf.Sin(t * 2.2f) * 0.12f, -0.25f * t + Mathf.Sin(t * 3f) * 0.05f, -0.18f - t * 0.75f);
                    b.Beam(previous, point, Mathf.Lerp(0.06f, 0.02f, t - 1f / 6f), Mathf.Lerp(0.06f, 0.015f, t), 5, dark);
                    previous = point;
                }
                b.Push(previous, Quaternion.Euler(-100f, 0, 0));
                b.Cone(Vector3.zero, 0.05f, 0.12f, 4, claw);
                b.Pop();
            });

            AddPart(model, "Gargoyle.Head", new Vector3(0, 1.32f, 0.3f), PartRole.Head, b =>
            {
                b.Sphere(new Vector3(0, 0, -0.02f), new Vector3(0.14f, 0.13f, 0.15f), 4, 8, stone);
                b.Sphere(new Vector3(0, -0.04f, 0.13f), new Vector3(0.09f, 0.075f, 0.1f), 3, 7, stone * 1.05f);
                b.Sphere(new Vector3(0, -0.1f, 0.1f), new Vector3(0.075f, 0.04f, 0.08f), 3, 6, dark);
                b.Box(new Vector3(0, 0.055f, 0.08f), new Vector3(0.2f, 0.035f, 0.07f), Quaternion.Euler(-12f, 0, 0), dark);
                foreach (float side in new[] { -1f, 1f })
                {
                    b.Sphere(new Vector3(side * 0.055f, 0.02f, 0.12f), new Vector3(0.025f, 0.018f, 0.012f), 2, 5, Palette.Ember, 4f);
                    b.Beam(new Vector3(side * 0.08f, 0.08f, -0.04f), new Vector3(side * 0.16f, 0.2f, -0.14f), 0.035f, 0.02f, 5, claw);
                    b.Beam(new Vector3(side * 0.16f, 0.2f, -0.14f), new Vector3(side * 0.15f, 0.3f, -0.26f), 0.02f, 0f, 5, claw);
                    b.Beam(new Vector3(side * 0.12f, 0.0f, -0.05f), new Vector3(side * 0.22f, 0.04f, -0.1f), 0.03f, 0f, 4, dark);
                    b.Beam(new Vector3(side * 0.03f, -0.11f, 0.17f), new Vector3(side * 0.035f, -0.16f, 0.17f), 0.012f, 0f, 3, claw);
                }
            });

            foreach (float side in new[] { -1f, 1f })
            {
                AddPart(model, "Gargoyle.Arm", new Vector3(side * 0.3f, 1.2f, 0.18f), side < 0 ? PartRole.ArmLeft : PartRole.ArmRight, b =>
                {
                    Vector3 elbow = new Vector3(side * 0.08f, -0.24f, 0.08f);
                    Vector3 wrist = new Vector3(side * 0.06f, -0.42f, 0.3f);
                    b.Beam(Vector3.zero, elbow, 0.08f, 0.065f, 6, stone);
                    b.Sphere(elbow, Vector3.one * 0.06f, 2, 6, stone);
                    b.Beam(elbow, wrist, 0.06f, 0.045f, 6, dark);
                    for (int f = -1; f <= 1; f++)
                        b.Beam(wrist, wrist + new Vector3(side * 0.02f + f * 0.035f, -0.08f, 0.1f), 0.02f, 0.003f, 4, claw);
                });

                AddPart(model, "Gargoyle.Wing", new Vector3(side * 0.18f, 1.24f, -0.12f), side < 0 ? PartRole.WingLeft : PartRole.WingRight, b =>
                {
                    // A bat-like wing: an arm bone with three finger struts and membrane stretched between them.
                    Vector3 elbow = new Vector3(side * 0.5f, 0.3f, -0.12f);
                    Vector3 wrist = new Vector3(side * 0.95f, 0.38f, -0.18f);
                    Vector3[] tips =
                    {
                        new Vector3(side * 1.45f, 0.15f, -0.22f),
                        new Vector3(side * 1.25f, -0.35f, -0.24f),
                        new Vector3(side * 0.8f, -0.6f, -0.22f)
                    };
                    Vector3 root = new Vector3(side * 0.08f, -0.42f, -0.06f);
                    b.Beam(Vector3.zero, elbow, 0.055f, 0.045f, 6, stone);
                    b.Beam(elbow, wrist, 0.045f, 0.035f, 6, stone);
                    b.Cone(wrist, 0.04f, 0.12f, 4, claw);
                    foreach (var tip in tips)
                        b.Beam(wrist, tip, 0.025f, 0.008f, 4, dark);

                    Color membrane = new Color(0.22f, 0.2f, 0.24f);
                    void Panel(Vector3 a, Vector3 c, Vector3 d)
                    {
                        b.Triangle(a, c, d, Vector3.back, membrane);
                        b.Triangle(a, c, d, Vector3.forward, membrane);
                    }
                    Panel(wrist, tips[0], tips[1] * 0.97f + Vector3.up * 0.06f);
                    Panel(wrist, tips[1], tips[2] * 0.97f + Vector3.up * 0.05f);
                    Panel(wrist, tips[2], root);
                    Panel(Vector3.zero, elbow, root);
                    Panel(elbow, wrist, root);
                });
            }
        }
    }
}
