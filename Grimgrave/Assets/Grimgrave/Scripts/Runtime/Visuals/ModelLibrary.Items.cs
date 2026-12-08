using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Visuals
{
    public static partial class ModelLibrary
    {
        // ---- Hands and weapons (authored in grip space: +Z runs out of the fist) ---------------

        public static Mesh Gauntlet(bool left) => Cached($"Gauntlet.{left}", b =>
        {
            float s = left ? -1f : 1f;
            b.Box(new Vector3(0, -0.01f, -0.03f), new Vector3(0.075f, 0.09f, 0.1f), Palette.Iron);
            b.Box(new Vector3(0, 0.0f, 0.035f), new Vector3(0.08f, 0.075f, 0.045f), Palette.HollowSteel);
            b.Box(new Vector3(s * -0.045f, 0.03f, 0.0f), new Vector3(0.03f, 0.03f, 0.07f), Palette.HollowSteel);
            b.Push(new Vector3(0, -0.01f, -0.08f), Quaternion.Euler(-90f, 0, 0));
            b.Cylinder(Vector3.zero, 0.045f, 0.06f, 0.1f, 8, Palette.Rust);
            b.Pop();
            b.Box(new Vector3(0, 0.046f, -0.02f), new Vector3(0.03f, 0.006f, 0.03f), Palette.Gold * 0.7f);
        });

        public static Mesh Weapon(WeaponType type) => Cached($"Weapon.{type}", b =>
        {
            switch (type)
            {
                case WeaponType.Sword: Sword(b); break;
                case WeaponType.Bow: Bow(b); break;
                case WeaponType.TarBomb: TarPot(b); break;
                case WeaponType.Flamethrower: Flamethrower(b); break;
                case WeaponType.HolyWater: HolyFlask(b); break;
                default: Crossbow(b); break;
            }
        });

        /// <summary>Total length of the sword blade from the hand, used for hit detection.</summary>
        public const float SwordReach = 1.0f;

        private static void Sword(MeshBuilder b)
        {
            b.Beam(new Vector3(0, 0, -0.09f), new Vector3(0, 0, 0.1f), 0.018f, 0.018f, 6, Palette.WoodDark);
            b.Sphere(new Vector3(0, 0, -0.11f), Vector3.one * 0.03f, 2, 6, Palette.Gold, 0.2f);
            b.Box(new Vector3(0, 0, 0.11f), new Vector3(0.2f, 0.03f, 0.035f), Palette.Iron);
            b.Box(new Vector3(0, 0, 0.12f), new Vector3(0.05f, 0.04f, 0.03f), Palette.Crimson, 0.6f);
            b.Box(new Vector3(0, 0, 0.55f), new Vector3(0.055f, 0.012f, 0.84f), Palette.StoneLight);
            b.Box(new Vector3(0, 0.0f, 0.55f), new Vector3(0.012f, 0.016f, 0.84f), Palette.HollowSteel);
            b.Push(new Vector3(0, 0, 0.97f), Quaternion.Euler(90f, 0, 0));
            b.Cone(Vector3.zero, 0.04f, 0.09f, 4, Palette.StoneLight, angleOffset: 45f);
            b.Pop();
        }

        /// <summary>Half the bow's height; the string runs between (0, ±BowHalfHeight, -0.1).</summary>
        public const float BowHalfHeight = 0.62f;

        private static void Bow(MeshBuilder b)
        {
            // Limbs curve along Y, arrows leave along +Z. Grip sits at the origin.
            b.Box(Vector3.zero, new Vector3(0.04f, 0.14f, 0.05f), Palette.Rags);
            Vector3 previous = new Vector3(0, 0.07f, 0);
            Vector3 previousLow = new Vector3(0, -0.07f, 0);
            for (int i = 1; i <= 5; i++)
            {
                float t = i / 5f;
                float y = 0.07f + t * (BowHalfHeight - 0.07f);
                float z = Mathf.Sin(t * Mathf.PI * 0.5f) * -0.1f;
                Vector3 point = new Vector3(0, y, z);
                Vector3 low = new Vector3(0, -y, z);
                float radius = Mathf.Lerp(0.022f, 0.012f, t);
                b.Beam(previous, point, radius + 0.003f, radius, 4, Palette.WoodDark);
                b.Beam(previousLow, low, radius + 0.003f, radius, 4, Palette.WoodDark);
                previous = point;
                previousLow = low;
            }
            b.Sphere(previous, Vector3.one * 0.018f, 2, 4, Palette.Bone);
            b.Sphere(previousLow, Vector3.one * 0.018f, 2, 4, Palette.Bone);
        }

        public static Mesh Arrow(bool fire, bool poison) => Cached($"Arrow.{fire}.{poison}", b =>
        {
            Color tip = fire ? Palette.Ember : poison ? Palette.Poison : Palette.Iron;
            float glow = fire || poison ? 2.5f : 0f;
            b.Beam(new Vector3(0, 0, -0.7f), new Vector3(0, 0, 0.05f), 0.008f, 0.008f, 4, Palette.Wood);
            b.Push(new Vector3(0, 0, 0.05f), Quaternion.Euler(90f, 0, 0));
            b.Cone(Vector3.zero, 0.02f, 0.07f, 4, tip, glow);
            b.Pop();
            for (int i = 0; i < 3; i++)
            {
                b.Push(new Vector3(0, 0, -0.62f), Quaternion.Euler(0, 0, i * 120f));
                b.Quad(new Vector3(0, 0.005f, -0.08f), new Vector3(0, 0.04f, -0.06f), new Vector3(0, 0.03f, 0.04f), new Vector3(0, 0.005f, 0.06f),
                    Vector3.right, Palette.Crimson);
                b.Quad(new Vector3(0, 0.005f, -0.08f), new Vector3(0, 0.04f, -0.06f), new Vector3(0, 0.03f, 0.04f), new Vector3(0, 0.005f, 0.06f),
                    Vector3.left, Palette.Crimson);
                b.Pop();
            }
        });

        private static void Crossbow(MeshBuilder b)
        {
            // Mounted on the aim pose: bolts leave along +Z.
            b.Box(new Vector3(0, -0.03f, 0.05f), new Vector3(0.05f, 0.06f, 0.5f), Palette.WoodDark);
            b.Box(new Vector3(0, -0.1f, -0.05f), new Vector3(0.04f, 0.12f, 0.06f), Palette.Wood);
            b.Box(new Vector3(0, 0.005f, 0.1f), new Vector3(0.02f, 0.01f, 0.4f), Palette.Iron);
            foreach (float side in new[] { 1f, -1f })
            {
                b.Beam(new Vector3(0, -0.01f, 0.28f), new Vector3(side * 0.2f, -0.01f, 0.22f), 0.016f, 0.012f, 4, Palette.Iron);
                b.Beam(new Vector3(side * 0.2f, -0.01f, 0.22f), new Vector3(side * 0.3f, -0.01f, 0.12f), 0.012f, 0.009f, 4, Palette.Iron);
                b.Beam(new Vector3(side * 0.3f, -0.01f, 0.12f), new Vector3(0, 0.0f, -0.02f), 0.004f, 0.004f, 3, Palette.Bone);
            }
            b.Box(new Vector3(0, 0.03f, 0.32f), new Vector3(0.04f, 0.03f, 0.03f), Palette.Gold, 0.3f);
        }

        public static Mesh Stake(bool large) => Cached($"Stake.{large}", b =>
        {
            float scale = large ? 2.4f : 1f;
            b.Beam(new Vector3(0, 0, -0.35f * scale), new Vector3(0, 0, 0.2f * scale), 0.02f * scale, 0.02f * scale, 5, Palette.Wood);
            b.Push(new Vector3(0, 0, 0.2f * scale), Quaternion.Euler(90f, 0, 0));
            b.Cone(Vector3.zero, 0.03f * scale, 0.14f * scale, 4, Palette.HollowSteel);
            b.Pop();
            b.Cylinder(new Vector3(0, 0, -0.35f * scale), 0.028f * scale, 0.028f * scale, 0.0f, 5, Palette.Iron);
        });

        private static void TarPot(MeshBuilder b)
        {
            b.Sphere(Vector3.zero, new Vector3(0.07f, 0.065f, 0.07f), 3, 7, Palette.Iron);
            b.Cylinder(new Vector3(0, 0.05f, 0), 0.03f, 0.035f, 0.04f, 6, Palette.Iron);
            b.Disc(new Vector3(0, 0.09f, 0), 0.03f, 6, Palette.Tar);
            b.Beam(new Vector3(0, 0.09f, 0), new Vector3(0.02f, 0.14f, 0.01f), 0.006f, 0.004f, 3, Palette.Rags);
            b.Torus(new Vector3(0, 0.01f, 0), 0.07f, 0.008f, 10, 3, Palette.Rust);
        }

        public static Mesh TarGlob() => Cached("TarGlob", b =>
        {
            b.Sphere(Vector3.zero, new Vector3(0.22f, 0.18f, 0.24f), 3, 6, Palette.Tar);
            b.Sphere(new Vector3(0.12f, 0.05f, -0.1f), Vector3.one * 0.08f, 2, 5, Palette.Tar);
        });

        private static void HolyFlask(MeshBuilder b)
        {
            b.Sphere(Vector3.zero, new Vector3(0.055f, 0.06f, 0.055f), 3, 8, new Color(0.65f, 0.85f, 1f), 1.4f);
            b.Cylinder(new Vector3(0, 0.05f, 0), 0.018f, 0.016f, 0.06f, 6, new Color(0.7f, 0.85f, 0.95f), 0.6f);
            b.Cylinder(new Vector3(0, 0.105f, 0), 0.02f, 0.02f, 0.02f, 6, Palette.WoodDark);
            b.Torus(new Vector3(0, 0.0f, 0), 0.056f, 0.006f, 10, 3, Palette.Gold);
            b.Box(new Vector3(0, 0.0f, 0.056f), new Vector3(0.006f, 0.04f, 0.004f), Palette.Gold, 0.5f);
            b.Box(new Vector3(0, 0.008f, 0.056f), new Vector3(0.025f, 0.006f, 0.004f), Palette.Gold, 0.5f);
        }

        private static void Flamethrower(MeshBuilder b)
        {
            // Mounted on the aim pose: flame leaves along +Z from the nozzle at (0, 0.02, 0.42).
            b.Push(new Vector3(0, 0.02f, -0.1f), Quaternion.Euler(90f, 0, 0));
            b.Cylinder(Vector3.zero, 0.035f, 0.03f, 0.5f, 8, Palette.Iron);
            b.Pop();
            b.Push(new Vector3(0, 0.02f, 0.38f), Quaternion.Euler(90f, 0, 0));
            b.Cylinder(Vector3.zero, 0.03f, 0.05f, 0.06f, 8, Palette.Rust, capTop: false);
            b.Pop();
            b.Push(new Vector3(0, -0.06f, -0.06f), Quaternion.Euler(90f, 0, 0));
            b.Cylinder(Vector3.zero, 0.06f, 0.06f, 0.2f, 8, Palette.Rust);
            b.Pop();
            b.Box(new Vector3(0, -0.1f, -0.1f), new Vector3(0.035f, 0.11f, 0.05f), Palette.WoodDark);
            b.Box(new Vector3(0, 0.02f, 0.43f), new Vector3(0.03f, 0.03f, 0.01f), Palette.Ember, 3f);
        }

        // ---- Events -----------------------------------------------------------------------------

        public static Mesh GoldChest() => Cached("GoldChest", b =>
        {
            const float halfWidth = 0.45f, halfDepth = 0.3f, bodyHeight = 0.5f;
            Color band = Color.Lerp(Palette.Gold, Palette.Iron, 0.35f);

            // Body, with a dark base trim and plank seams across the front and back.
            b.Box(new Vector3(0, bodyHeight * 0.5f, 0), new Vector3(halfWidth * 2f, bodyHeight, halfDepth * 2f), Palette.Wood);
            b.Box(new Vector3(0, 0.03f, 0), new Vector3(halfWidth * 2f + 0.03f, 0.06f, halfDepth * 2f + 0.03f), Palette.WoodDark);
            foreach (float y in new[] { 0.2f, 0.35f })
            foreach (float z in new[] { -1f, 1f })
                b.Box(new Vector3(0, y, z * (halfDepth + 0.002f)), new Vector3(halfWidth * 2f - 0.02f, 0.012f, 0.006f), Palette.WoodDark);

            // A rounded lid exactly as deep as the body, so nothing pokes out past its curve.
            ChestArch(b, -halfWidth - 0.01f, halfWidth + 0.01f, halfDepth + 0.01f, bodyHeight, Palette.WoodDark);
            b.Box(new Vector3(0, bodyHeight, 0), new Vector3(halfWidth * 2f + 0.04f, 0.04f, halfDepth * 2f + 0.04f), Palette.Iron);

            // Two metal straps that run down the body and follow the lid's curve over the top.
            foreach (float x in new[] { -0.28f, 0.28f })
            {
                b.Box(new Vector3(x, bodyHeight * 0.5f + 0.03f, 0), new Vector3(0.07f, bodyHeight - 0.06f, halfDepth * 2f + 0.02f), band, 0.25f);
                ChestArch(b, x - 0.035f, x + 0.035f, halfDepth + 0.025f, bodyHeight, band, 0.25f);
            }

            // Lock plate on the front, glinting gold.
            b.Box(new Vector3(0, bodyHeight - 0.03f, halfDepth + 0.015f), new Vector3(0.13f, 0.15f, 0.03f), Palette.Gold, 1.2f);
            b.Box(new Vector3(0, bodyHeight - 0.05f, halfDepth + 0.032f), new Vector3(0.025f, 0.05f, 0.006f), Palette.Iron);
        });

        /// <summary>A half-round lid (or a strap over one) along x, standing on y = <paramref name="baseY"/>.</summary>
        private static void ChestArch(MeshBuilder b, float x0, float x1, float radius, float baseY, Color color, float glow = 0f)
        {
            const int segments = 10;
            Vector3 Point(float x, float angle) => new Vector3(x, baseY + Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius);
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * i / segments, a1 = Mathf.PI * (i + 1) / segments, mid = (a0 + a1) * 0.5f;
                Vector3 outward = new Vector3(0f, Mathf.Sin(mid), Mathf.Cos(mid));
                b.Quad(Point(x0, a0), Point(x1, a0), Point(x1, a1), Point(x0, a1), outward, color, glow);
                b.Triangle(new Vector3(x0, baseY, 0f), Point(x0, a0), Point(x0, a1), Vector3.left, color, glow);
                b.Triangle(new Vector3(x1, baseY, 0f), Point(x1, a0), Point(x1, a1), Vector3.right, color, glow);
            }
        }

        public static Mesh CursedTombstone() => Cached("CursedTombstone", b =>
        {
            b.Box(new Vector3(0, 0.1f, 0), new Vector3(1.4f, 0.2f, 0.9f), Palette.StoneDark);
            b.Box(new Vector3(0, 0.95f, 0), new Vector3(0.9f, 1.5f, 0.25f), new Color(0.22f, 0.24f, 0.22f));
            b.Push(new Vector3(0, 1.7f, 0), Quaternion.Euler(90, 0, 0));
            b.Cylinder(new Vector3(0, -0.125f, 0), 0.45f, 0.45f, 0.25f, 8, new Color(0.22f, 0.24f, 0.22f), capBottom: true);
            b.Pop();
            b.Box(new Vector3(0, 1.3f, 0.13f), new Vector3(0.1f, 0.7f, 0.02f), Palette.Cursed, 3f);
            b.Box(new Vector3(0, 1.4f, 0.13f), new Vector3(0.45f, 0.1f, 0.02f), Palette.Cursed, 3f);
            b.Sphere(new Vector3(0, 0.2f, 0.75f), new Vector3(0.6f, 0.18f, 0.5f), 2, 6, Palette.Dirt);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3(-0.45f + i * 0.3f, 0.25f, 0.8f);
                b.Beam(p, p + new Vector3(0.05f, 0.25f, 0.1f), 0.03f, 0.02f, 4, Palette.Bone);
            }
        });

        public static Mesh Rat() => Cached("Rat", b =>
        {
            b.Sphere(new Vector3(0, 0.08f, 0), new Vector3(0.08f, 0.07f, 0.14f), 2, 6, new Color(0.25f, 0.21f, 0.2f));
            b.Sphere(new Vector3(0, 0.09f, 0.14f), new Vector3(0.05f, 0.045f, 0.06f), 2, 5, new Color(0.25f, 0.21f, 0.2f));
            b.Box(new Vector3(-0.02f, 0.11f, 0.19f), new Vector3(0.015f, 0.015f, 0.01f), Palette.Blood, 3f);
            b.Box(new Vector3(0.02f, 0.11f, 0.19f), new Vector3(0.015f, 0.015f, 0.01f), Palette.Blood, 3f);
            b.Beam(new Vector3(0, 0.07f, -0.13f), new Vector3(0, 0.03f, -0.35f), 0.012f, 0.004f, 3, new Color(0.6f, 0.45f, 0.45f));
        });

        public static Mesh MoonstoneIdol() => Cached("MoonstoneIdol", b =>
        {
            b.Cylinder(Vector3.zero, 1.0f, 0.9f, 0.3f, 6, Palette.StoneDark);
            b.Cylinder(new Vector3(0, 0.3f, 0), 0.6f, 0.45f, 1.0f, 6, Palette.Stone);
            for (int i = 0; i < 3; i++)
            {
                b.Push(Vector3.zero, Yaw(i * 120f));
                b.Beam(new Vector3(0.5f, 1.2f, 0), new Vector3(0.75f, 2.4f, 0), 0.08f, 0.02f, 4, Palette.Iron);
                b.Pop();
            }
            b.Push(new Vector3(0, 1.3f, 0));
            b.Cone(new Vector3(0, 0.55f, 0), 0.4f, 0.9f, 5, Palette.Moonstone, 2.4f);
            b.Push(new Vector3(0, 0.55f, 0), Quaternion.Euler(180f, 0, 0));
            b.Cone(Vector3.zero, 0.4f, 0.55f, 5, Palette.Moonstone, 2.4f);
            b.Pop();
            b.Pop();
        });
    }
}
