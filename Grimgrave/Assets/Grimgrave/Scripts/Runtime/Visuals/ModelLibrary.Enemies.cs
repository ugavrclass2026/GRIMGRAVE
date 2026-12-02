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
                    Humanoid(model, type, new HumanoidStyle
                    {
                        Scale = 2.2f, Skin = new Color(0.33f, 0.38f, 0.3f), Cloth = new Color(0.2f, 0.15f, 0.14f),
                        Eyes = Palette.Ember, Hunch = 22f, ReachForward = true, Bloated = true
                    });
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
            public bool Bloated;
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
                if (s.Bloated)
                {
                    b.Sphere(new Vector3(0, 0.3f * k, 0.06f * k), new Vector3(0.32f, 0.33f, 0.3f) * k, 4, 7, s.Skin);
                    for (int i = 0; i < 3; i++)
                        b.Box(new Vector3(0, (0.42f + i * 0.08f) * k, 0.3f * k), new Vector3(0.3f, 0.025f, 0.05f) * k, Palette.Bone);
                }
                else if (s.Armored)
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
            foreach (float side in new[] { -1f, 1f })
            {
                AddPart(model, "Gargoyle.Leg", new Vector3(side * 0.18f, 0.7f, -0.05f), side < 0 ? PartRole.LegLeft : PartRole.LegRight, b =>
                {
                    b.Beam(Vector3.zero, new Vector3(0, -0.3f, 0.2f), 0.11f, 0.08f, 5, stone);
                    b.Beam(new Vector3(0, -0.3f, 0.2f), new Vector3(0, -0.66f, -0.02f), 0.08f, 0.06f, 5, stone);
                    b.Box(new Vector3(0, -0.68f, 0.06f), new Vector3(0.16f, 0.06f, 0.24f), stone * 0.8f);
                });
            }
            AddPart(model, "Gargoyle.Body", new Vector3(0, 0.7f, 0), PartRole.Body, b =>
            {
                b.Push(new Vector3(0, 0.05f, 0), Quaternion.Euler(35f, 0, 0));
                b.Box(new Vector3(0, 0.32f, 0), new Vector3(0.55f, 0.65f, 0.36f), stone);
                b.Box(new Vector3(0, 0.3f, 0.17f), new Vector3(0.38f, 0.4f, 0.06f), stone * 0.85f);
                b.Pop();
                b.Beam(new Vector3(0, 0.05f, -0.15f), new Vector3(0, -0.4f, -0.7f), 0.07f, 0.02f, 4, stone);
            });
            AddPart(model, "Gargoyle.Head", new Vector3(0, 1.25f, 0.35f), PartRole.Head, b =>
            {
                b.Box(Vector3.zero, new Vector3(0.28f, 0.26f, 0.3f), stone);
                b.Box(new Vector3(0, -0.06f, 0.18f), new Vector3(0.2f, 0.14f, 0.16f), stone * 0.9f);
                b.Box(new Vector3(-0.07f, 0.04f, 0.155f), new Vector3(0.05f, 0.03f, 0.02f), Palette.Ember, 4f);
                b.Box(new Vector3(0.07f, 0.04f, 0.155f), new Vector3(0.05f, 0.03f, 0.02f), Palette.Ember, 4f);
                b.Beam(new Vector3(0.1f, 0.12f, -0.02f), new Vector3(0.2f, 0.38f, -0.18f), 0.05f, 0f, 4, Palette.Bone);
                b.Beam(new Vector3(-0.1f, 0.12f, -0.02f), new Vector3(-0.2f, 0.38f, -0.18f), 0.05f, 0f, 4, Palette.Bone);
            });
            foreach (float side in new[] { -1f, 1f })
            {
                AddPart(model, "Gargoyle.Arm", new Vector3(side * 0.32f, 1.1f, 0.22f), side < 0 ? PartRole.ArmLeft : PartRole.ArmRight, b =>
                {
                    b.Beam(Vector3.zero, new Vector3(side * 0.08f, -0.35f, 0.3f), 0.08f, 0.06f, 5, stone);
                    for (int f = 0; f < 3; f++)
                        b.Beam(new Vector3(side * 0.08f, -0.35f, 0.3f), new Vector3(side * (0.03f + f * 0.05f), -0.48f, 0.42f), 0.02f, 0f, 3, Palette.Bone);
                });
                AddPart(model, "Gargoyle.Wing", new Vector3(side * 0.18f, 1.15f, -0.15f), side < 0 ? PartRole.WingLeft : PartRole.WingRight, b =>
                {
                    Vector3 elbow = new Vector3(side * 0.6f, 0.35f, -0.15f);
                    Vector3 tip = new Vector3(side * 1.25f, 0.2f, -0.2f);
                    b.Beam(Vector3.zero, elbow, 0.05f, 0.04f, 4, stone);
                    b.Beam(elbow, tip, 0.04f, 0.01f, 4, stone);
                    Color membrane = new Color(0.24f, 0.22f, 0.25f);
                    Vector3 lower = new Vector3(side * 0.9f, -0.55f, -0.2f);
                    Vector3 root = new Vector3(side * 0.1f, -0.45f, -0.1f);
                    b.Quad(Vector3.zero, elbow, lower, root, Vector3.back, membrane);
                    b.Quad(Vector3.zero, elbow, lower, root, Vector3.forward, membrane);
                    b.Triangle(elbow, tip, lower, Vector3.back, membrane);
                    b.Triangle(elbow, tip, lower, Vector3.forward, membrane);
                });
            }
        }
    }
}
