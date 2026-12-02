using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Visuals
{
    /// <summary>A tower's static body plus an optional turret that turns to face its target.</summary>
    public readonly struct TowerModel
    {
        public readonly Mesh Body;
        public readonly Mesh Turret;
        public readonly Vector3 TurretPivot;
        /// <summary>Where projectiles leave, in turret space.</summary>
        public readonly Vector3 Muzzle;

        public TowerModel(Mesh body, Mesh turret, Vector3 turretPivot, Vector3 muzzle)
        {
            Body = body;
            Turret = turret;
            TurretPivot = turretPivot;
            Muzzle = muzzle;
        }
    }

    public static partial class ModelLibrary
    {
        /// <summary>Height at which wall segments attach to a wall outpost.</summary>
        public const float WallHeight = 2.3f;

        public static TowerModel Tower(TowerType type, UpgradePath upgrade)
        {
            string key = $"Tower.{type}.{upgrade}";
            switch (type)
            {
                case TowerType.ArcherOutpost:
                    return new TowerModel(Cached(key, b => ArcherBody(b, upgrade)), Cached("Turret.Archer", ArcherTurret),
                        new Vector3(0, 4.1f, 0), new Vector3(0.15f, 1.1f, 0.5f));
                case TowerType.WallOutpost:
                    return new TowerModel(Cached(key, b => WallOutpostBody(b, upgrade)), null, Vector3.zero, Vector3.zero);
                case TowerType.TarFlinger:
                    return new TowerModel(Cached(key, b => TarFlingerBody(b, upgrade)),
                        Cached($"Turret.Tar.{upgrade}", b => TarFlingerTurret(b, upgrade)),
                        new Vector3(0, 0.55f, 0), new Vector3(0, 2.4f, -0.6f));
                case TowerType.Scorcher:
                    return new TowerModel(Cached(key, b => ScorcherBody(b, upgrade)),
                        Cached($"Turret.Scorcher.{upgrade}", b => ScorcherTurret(b, upgrade)),
                        new Vector3(0, 2.3f, 0), new Vector3(0, 0.05f, 0.95f));
                case TowerType.GoldMine:
                    return new TowerModel(Cached(key, b => GoldMineBody(b, upgrade)), null, Vector3.zero, Vector3.zero);
                case TowerType.Barrack:
                    return new TowerModel(Cached(key, b => BarrackBody(b, upgrade)), null, Vector3.zero, Vector3.zero);
                case TowerType.HolyFountain:
                    return new TowerModel(Cached(key, b => FountainBody(b, upgrade)), null, Vector3.zero, Vector3.zero);
                default:
                    return new TowerModel(Cached(key, b => ExecutorBody(b, upgrade)),
                        Cached($"Turret.Executor.{upgrade}", b => ExecutorTurret(b, upgrade)),
                        new Vector3(0, 0.95f, 0), new Vector3(0, 0.7f, 1.6f));
            }
        }

        // ---- Archer outpost ---------------------------------------------------------------------

        private static void ArcherBody(MeshBuilder b, UpgradePath upgrade)
        {
            Plinth(b, 1.45f);
            const float platform = 4f;
            foreach (var corner in new[] { new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
            {
                b.Beam(corner * 0.95f + Vector3.up * 0.5f, corner * 0.8f + Vector3.up * 6.1f, 0.13f, 0.11f, 5, Palette.WoodDark);
                b.Beam(corner * 0.95f + Vector3.up * 0.8f, new Vector3(-corner.x, 0, corner.z) * 0.85f + Vector3.up * 3.6f, 0.06f, 0.06f, 4, Palette.Wood);
            }
            b.Box(new Vector3(0, platform, 0), new Vector3(2.3f, 0.18f, 2.3f), Palette.Wood);
            for (int side = 0; side < 4; side++)
            {
                b.Push(Vector3.zero, Yaw(side * 90f));
                b.Box(new Vector3(0, platform + 0.55f, 1.1f), new Vector3(2.3f, 0.08f, 0.08f), Palette.Wood);
                for (int i = -2; i <= 2; i++)
                    b.Box(new Vector3(i * 0.5f, platform + 0.3f, 1.1f), new Vector3(0.07f, 0.55f, 0.07f), Palette.WoodDark);
                b.Pop();
            }
            b.Cone(new Vector3(0, 6.1f, 0), 1.75f, 1.6f, 4, Palette.Slate, angleOffset: 45f);
            b.Beam(new Vector3(0, 7.6f, 0), new Vector3(0, 8.1f, 0), 0.05f, 0.02f, 4, Palette.Iron);

            if (upgrade == UpgradePath.A)
            {
                b.Cylinder(new Vector3(0.75f, platform + 0.09f, 0.75f), 0.22f, 0.3f, 0.3f, 6, Palette.Iron);
                b.Sphere(new Vector3(0.75f, platform + 0.45f, 0.75f), new Vector3(0.22f, 0.18f, 0.22f), 3, 6, Palette.Ember, 2.5f);
                Pennant(b, new Vector3(0, 7.4f, 0), 1.2f, Palette.Ember, 0.4f);
            }
            else if (upgrade == UpgradePath.B)
            {
                b.Cylinder(new Vector3(-0.75f, platform + 0.09f, 0.75f), 0.25f, 0.2f, 0.35f, 6, Palette.Iron);
                b.Disc(new Vector3(-0.75f, platform + 0.42f, 0.75f), 0.2f, 6, Palette.Poison, 1.8f);
                for (int i = 0; i < 3; i++)
                    b.Box(new Vector3(0.6f + i * 0.15f, platform + 0.2f, -0.8f), new Vector3(0.08f, 0.22f, 0.08f), Palette.Poison, 1.2f);
                Pennant(b, new Vector3(0, 7.4f, 0), 1.2f, Palette.Poison, 0.3f);
            }
        }

        private static void ArcherTurret(MeshBuilder b)
        {
            // Hooded archer standing on the platform, facing +Z.
            b.Cylinder(new Vector3(0, 0.1f, 0), 0.32f, 0.2f, 1.0f, 6, Palette.Velvet);
            b.Sphere(new Vector3(0, 1.25f, 0.02f), new Vector3(0.17f, 0.2f, 0.17f), 3, 6, Palette.Velvet);
            b.Box(new Vector3(0, 1.22f, 0.15f), new Vector3(0.18f, 0.12f, 0.05f), new Color(0.05f, 0.04f, 0.05f));
            b.Box(new Vector3(-0.05f, 1.24f, 0.17f), new Vector3(0.03f, 0.02f, 0.02f), Palette.Candle, 2f);
            b.Box(new Vector3(0.05f, 1.24f, 0.17f), new Vector3(0.03f, 0.02f, 0.02f), Palette.Candle, 2f);
            b.Beam(new Vector3(0.2f, 0.95f, 0.05f), new Vector3(0.15f, 1.0f, 0.5f), 0.05f, 0.045f, 4, Palette.Velvet);
            b.Beam(new Vector3(-0.2f, 0.95f, 0.05f), new Vector3(0.05f, 1.05f, 0.35f), 0.05f, 0.045f, 4, Palette.Velvet);
            b.Push(new Vector3(0.15f, 1.05f, 0.52f));
            b.Beam(new Vector3(0, -0.55f, 0), new Vector3(0, -0.2f, 0.12f), 0.025f, 0.03f, 4, Palette.WoodDark);
            b.Beam(new Vector3(0, -0.2f, 0.12f), new Vector3(0, 0.2f, 0.12f), 0.03f, 0.03f, 4, Palette.WoodDark);
            b.Beam(new Vector3(0, 0.2f, 0.12f), new Vector3(0, 0.55f, 0), 0.03f, 0.025f, 4, Palette.WoodDark);
            b.Pop();
            b.Box(new Vector3(-0.2f, 0.7f, -0.25f), new Vector3(0.15f, 0.5f, 0.12f), Palette.Wood);
        }

        // ---- Wall outpost -----------------------------------------------------------------------

        private static void WallOutpostBody(MeshBuilder b, UpgradePath upgrade)
        {
            Plinth(b, 1.2f, 0.35f);
            float height = upgrade == UpgradePath.A ? 4.2f : 3.4f;
            b.Cylinder(new Vector3(0, 0.4f, 0), 0.85f, 0.7f, height - 0.4f, 4, Palette.Stone, angleOffset: 45f);
            b.Cylinder(new Vector3(0, height, 0), 0.85f, 0.85f, 0.25f, 4, Palette.StoneLight, angleOffset: 45f);
            for (int i = 0; i < 4; i++)
            {
                b.Push(Vector3.zero, Yaw(i * 90f));
                b.Box(new Vector3(0.42f, height + 0.45f, 0.42f), new Vector3(0.35f, 0.45f, 0.35f), Palette.Stone);
                b.Beam(new Vector3(0.42f, height + 0.65f, 0.42f), new Vector3(0.5f, height + 1.3f, 0.5f), 0.05f, 0f, 4, Palette.Iron);
                b.Pop();
            }
            b.Box(new Vector3(0, height * 0.6f, 0.62f), new Vector3(0.3f, 0.5f, 0.05f), Palette.Ember, 1.2f);

            if (upgrade == UpgradePath.A)
            {
                Pennant(b, new Vector3(0, height + 0.25f, 0), 1.8f, Palette.Crimson);
            }
            else if (upgrade == UpgradePath.B)
            {
                for (int i = 0; i < 4; i++)
                {
                    b.Push(Vector3.zero, Yaw(i * 90f + 45f));
                    b.Box(new Vector3(0, 1.0f, 0.9f), new Vector3(0.45f, 1.6f, 0.5f), Palette.StoneDark);
                    b.Pop();
                }
                b.Cylinder(new Vector3(0, 1.6f, 0), 0.9f, 0.88f, 0.15f, 4, Palette.Iron, angleOffset: 45f);
                b.Cylinder(new Vector3(0, 2.6f, 0), 0.82f, 0.8f, 0.15f, 4, Palette.Iron, angleOffset: 45f);
            }
        }

        /// <summary>A stone wall running along +Z for <paramref name="length"/> metres.</summary>
        public static Mesh WallSegment(float length, bool reinforced)
        {
            float rounded = Mathf.Max(0.5f, Mathf.Round(length * 4f) / 4f);
            return Cached($"Wall.{rounded:0.00}.{reinforced}", b =>
            {
                var rng = new Rng(Mathf.RoundToInt(rounded * 100));
                int blocks = Mathf.Max(1, Mathf.RoundToInt(rounded / 1.1f));
                float blockLength = rounded / blocks;
                for (int i = 0; i < blocks; i++)
                {
                    float z = (i + 0.5f) * blockLength;
                    b.Box(new Vector3(0, 0.55f, z), new Vector3(0.75f, 1.1f, blockLength - 0.04f), rng.Vary(Palette.StoneDark, 0.1f));
                    b.Box(new Vector3(0, 1.55f, z), new Vector3(0.65f, 0.9f, blockLength - 0.06f), rng.Vary(Palette.Stone, 0.12f));
                    b.Box(new Vector3(0, 2.08f, z), new Vector3(0.8f, 0.16f, blockLength), Palette.StoneLight);
                    b.Beam(new Vector3(0, 2.15f, z), new Vector3(0, 2.75f, z), 0.045f, 0f, 4, Palette.Iron);
                    if (reinforced)
                        b.Box(new Vector3(0, 1.2f, z), new Vector3(0.8f, 0.12f, blockLength), Palette.Iron);
                }
            });
        }

        // ---- Tar flinger ------------------------------------------------------------------------

        private static void TarFlingerBody(MeshBuilder b, UpgradePath upgrade)
        {
            Plinth(b, 1.55f, 0.4f);
            b.Cylinder(new Vector3(1.0f, 0.45f, -0.9f), 0.45f, 0.55f, 0.7f, 8, Palette.Iron);
            b.Disc(new Vector3(1.0f, 1.16f, -0.9f), 0.5f, 8, Palette.Tar);
            b.Sphere(new Vector3(1.0f, 1.18f, -0.85f), Vector3.one * 0.12f, 2, 5, Palette.Tar);
            if (upgrade == UpgradePath.A)
            {
                b.Cylinder(new Vector3(-1.0f, 0.45f, -0.9f), 0.4f, 0.5f, 0.65f, 8, Palette.Iron);
                b.Disc(new Vector3(-1.0f, 1.11f, -0.9f), 0.46f, 8, Palette.Tar);
                for (int i = 0; i < 4; i++)
                {
                    float x = -1.2f + i * 0.12f;
                    b.Beam(new Vector3(x, 1.05f, -0.45f), new Vector3(x, 0.55f - i * 0.05f, -0.42f), 0.04f, 0.015f, 4, Palette.Tar);
                }
            }
        }

        private static void TarFlingerTurret(MeshBuilder b, UpgradePath upgrade)
        {
            // Catapult frame. Fires toward +Z.
            b.Box(new Vector3(0.55f, 0.15f, 0), new Vector3(0.16f, 0.2f, 2.2f), Palette.Wood);
            b.Box(new Vector3(-0.55f, 0.15f, 0), new Vector3(0.16f, 0.2f, 2.2f), Palette.Wood);
            b.Box(new Vector3(0, 0.15f, 0.9f), new Vector3(1.2f, 0.16f, 0.16f), Palette.Wood);
            b.Box(new Vector3(0, 0.15f, -0.9f), new Vector3(1.2f, 0.16f, 0.16f), Palette.Wood);
            b.Beam(new Vector3(0.55f, 0.2f, 0.4f), new Vector3(0.5f, 1.4f, 0.1f), 0.08f, 0.07f, 4, Palette.WoodDark);
            b.Beam(new Vector3(-0.55f, 0.2f, 0.4f), new Vector3(-0.5f, 1.4f, 0.1f), 0.08f, 0.07f, 4, Palette.WoodDark);
            b.Box(new Vector3(0, 1.4f, 0.1f), new Vector3(1.15f, 0.14f, 0.14f), Palette.Wood);
            b.Beam(new Vector3(0, 0.3f, 0.6f), new Vector3(0, 2.3f, -0.55f), 0.09f, 0.07f, 5, Palette.WoodDark);
            b.Cylinder(new Vector3(0, 2.2f, -0.65f), 0.28f, 0.33f, 0.25f, 6, Palette.Iron);
            b.Sphere(new Vector3(0, 2.45f, -0.65f), new Vector3(0.24f, 0.14f, 0.24f), 2, 6, Palette.Tar);
            b.Cylinder(new Vector3(0, 0.25f, 0.6f), 0.22f, 0.22f, 0.12f, 6, Palette.Rust);
            if (upgrade == UpgradePath.B)
            {
                b.Push(new Vector3(0, 2.3f, -0.65f), Quaternion.Euler(-35f, 0, 0));
                b.Cylinder(Vector3.zero, 0.3f, 0.5f, 0.55f, 8, Palette.Rust, capTop: false);
                b.Pop();
            }
        }

        // ---- Scorcher ---------------------------------------------------------------------------

        private static void ScorcherBody(MeshBuilder b, UpgradePath upgrade)
        {
            Plinth(b, 1.35f, 0.45f);
            b.Cylinder(new Vector3(0, 0.5f, 0), 0.6f, 0.42f, 1.5f, 6, Palette.Iron);
            b.Cylinder(new Vector3(0, 2.0f, 0), 0.55f, 0.6f, 0.2f, 6, Palette.Rust);
            for (int i = 0; i < 3; i++)
            {
                b.Push(Vector3.zero, Yaw(i * 120f));
                b.Beam(new Vector3(0.95f, 0.5f, 0), new Vector3(0.5f, 1.8f, 0), 0.07f, 0.05f, 4, Palette.Iron);
                b.Pop();
            }
            b.Box(new Vector3(0, 1.2f, 0.5f), new Vector3(0.25f, 0.3f, 0.06f), Palette.Ember, 2f);
            if (upgrade == UpgradePath.B)
            {
                foreach (var p in new[] { new Vector3(1.0f, 0.45f, 0.7f), new Vector3(-1.05f, 0.45f, 0.5f) })
                {
                    b.Cylinder(p, 0.3f, 0.3f, 0.65f, 8, Palette.Wood);
                    b.Cylinder(p + Vector3.up * 0.15f, 0.31f, 0.31f, 0.06f, 8, Palette.Iron);
                    b.Cylinder(p + Vector3.up * 0.48f, 0.31f, 0.31f, 0.06f, 8, Palette.Iron);
                    b.Disc(p + Vector3.up * 0.66f, 0.27f, 8, Palette.Ember, 0.6f);
                }
            }
        }

        private static void ScorcherTurret(MeshBuilder b, UpgradePath upgrade)
        {
            // An iron dragon's head breathing toward +Z.
            b.Box(new Vector3(0, 0.1f, 0.1f), new Vector3(0.6f, 0.45f, 0.8f), Palette.Iron);
            b.Box(new Vector3(0, 0.0f, 0.6f), new Vector3(0.45f, 0.3f, 0.55f), Palette.Iron);
            b.Box(new Vector3(0, -0.12f, 0.6f), new Vector3(0.38f, 0.1f, 0.5f), Palette.Ember, 2.5f);
            b.Box(new Vector3(0.18f, 0.3f, 0.35f), new Vector3(0.08f, 0.05f, 0.08f), Palette.Ember, 3f);
            b.Box(new Vector3(-0.18f, 0.3f, 0.35f), new Vector3(0.08f, 0.05f, 0.08f), Palette.Ember, 3f);
            b.Beam(new Vector3(0.2f, 0.3f, -0.1f), new Vector3(0.35f, 0.75f, -0.45f), 0.07f, 0f, 4, Palette.Bone);
            b.Beam(new Vector3(-0.2f, 0.3f, -0.1f), new Vector3(-0.35f, 0.75f, -0.45f), 0.07f, 0f, 4, Palette.Bone);
            if (upgrade == UpgradePath.A)
            {
                b.Push(new Vector3(0, 0, 0.8f), Quaternion.Euler(90f, 0, 0));
                b.Cylinder(Vector3.zero, 0.2f, 0.42f, 0.3f, 8, Palette.Rust, capTop: false);
                b.Pop();
            }
        }

        // ---- Gold mine --------------------------------------------------------------------------

        private static void GoldMineBody(MeshBuilder b, UpgradePath upgrade)
        {
            var rng = new Rng(17);
            for (int i = 0; i < 7; i++)
            {
                Vector3 p = Quaternion.Euler(0, i * 52f, 0) * new Vector3(0, 0, -0.6f + rng.Range(-0.2f, 0.2f));
                p.x *= 1.4f;
                b.Sphere(p + Vector3.up * 0.4f, new Vector3(rng.Range(0.8f, 1.2f), rng.Range(0.7f, 1.3f), rng.Range(0.8f, 1.1f)), 3, 6,
                    rng.Vary(Palette.StoneDark, 0.12f));
            }
            b.Sphere(new Vector3(0, 0.6f, -0.5f), new Vector3(1.6f, 1.5f, 1.3f), 4, 7, Palette.StoneDark);
            b.Box(new Vector3(0, 0.75f, 0.65f), new Vector3(1.1f, 1.5f, 0.3f), new Color(0.02f, 0.02f, 0.02f));
            b.Box(new Vector3(0.62f, 0.8f, 0.75f), new Vector3(0.16f, 1.6f, 0.16f), Palette.Wood);
            b.Box(new Vector3(-0.62f, 0.8f, 0.75f), new Vector3(0.16f, 1.6f, 0.16f), Palette.Wood);
            b.Box(new Vector3(0, 1.65f, 0.75f), new Vector3(1.5f, 0.18f, 0.2f), Palette.Wood);
            b.Box(new Vector3(-0.4f, 0.03f, 1.6f), new Vector3(0.08f, 0.06f, 1.9f), Palette.Iron);
            b.Box(new Vector3(0.4f, 0.03f, 1.6f), new Vector3(0.08f, 0.06f, 1.9f), Palette.Iron);

            bool war = upgrade == UpgradePath.B;
            Color ore = war ? new Color(0.45f, 0.5f, 0.58f) : Palette.Gold;
            float oreGlow = war ? 0.2f : 0.9f;
            Cart(b, new Vector3(0, 0, 1.55f), ore, oreGlow);
            if (upgrade == UpgradePath.A)
            {
                Cart(b, new Vector3(1.3f, 0, 0.4f), ore, oreGlow);
                Lantern(b, new Vector3(-0.62f, 1.75f, 0.75f), 0.2f);
            }
            else if (war)
            {
                b.Box(new Vector3(-1.2f, 0.35f, 1.0f), new Vector3(0.5f, 0.7f, 0.4f), Palette.StoneDark);
                b.Box(new Vector3(-1.2f, 0.8f, 1.0f), new Vector3(0.75f, 0.22f, 0.3f), Palette.Iron);
                b.Box(new Vector3(-1.2f, 0.8f, 1.27f), new Vector3(0.18f, 0.12f, 0.25f), Palette.Iron);
                Pennant(b, new Vector3(0.7f, 1.7f, 0.75f), 1.2f, Palette.Crimson);
            }
        }

        private static void Cart(MeshBuilder b, Vector3 position, Color ore, float oreGlow)
        {
            b.Box(position + new Vector3(0, 0.45f, 0), new Vector3(0.8f, 0.45f, 1.0f), Palette.WoodDark);
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? -0.42f : 0.42f;
                float z = i % 2 == 0 ? -0.3f : 0.3f;
                b.Push(position + new Vector3(x, 0.18f, z), Quaternion.Euler(0, 0, 90));
                b.Cylinder(Vector3.down * 0.04f, 0.18f, 0.18f, 0.08f, 8, Palette.Iron, capBottom: true);
                b.Pop();
            }
            b.Sphere(position + new Vector3(0, 0.72f, 0), new Vector3(0.36f, 0.2f, 0.45f), 2, 6, ore, oreGlow);
        }

        // ---- Barrack ----------------------------------------------------------------------------

        private static void BarrackBody(MeshBuilder b, UpgradePath upgrade)
        {
            b.Box(new Vector3(0, 0.15f, -0.2f), new Vector3(3.0f, 0.3f, 2.6f), Palette.StoneDark);
            b.Box(new Vector3(0, 1.3f, -0.2f), new Vector3(2.7f, 2.0f, 2.3f), Palette.Stone);
            b.Push(new Vector3(0, 2.3f, -0.2f));
            b.Box(new Vector3(0, 0.6f, -0.62f), new Vector3(3.0f, 0.1f, 1.6f), Quaternion.Euler(-38f, 0, 0), Palette.Slate);
            b.Box(new Vector3(0, 0.6f, 0.62f), new Vector3(3.0f, 0.1f, 1.6f), Quaternion.Euler(38f, 0, 0), Palette.Slate);
            b.Pop();
            b.Box(new Vector3(1.32f, 2.65f, -0.2f), new Vector3(0.06f, 0.75f, 1.6f), Palette.Stone);
            b.Box(new Vector3(-1.32f, 2.65f, -0.2f), new Vector3(0.06f, 0.75f, 1.6f), Palette.Stone);
            b.Box(new Vector3(0.8f, 3.1f, -0.6f), new Vector3(0.35f, 0.9f, 0.35f), Palette.StoneDark);
            b.PointedArch(new Vector3(0, 0.3f, 0.96f), 0.8f, 1.5f, 0.06f, Palette.WoodDark);
            b.PointedArch(new Vector3(0.9f, 1.2f, 0.96f), 0.35f, 0.6f, 0.05f, Palette.Candle, 1.2f);
            b.PointedArch(new Vector3(-0.9f, 1.2f, 0.96f), 0.35f, 0.6f, 0.05f, Palette.Candle, 1.2f);
            Pennant(b, new Vector3(-1.2f, 0.3f, 1.1f), 2.4f, Palette.Crimson);

            if (upgrade == UpgradePath.A)
            {
                b.Push(new Vector3(1.75f, 0.55f, 0.9f), Quaternion.Euler(0, 0, 90));
                b.Cylinder(Vector3.down * 0.08f, 0.38f, 0.38f, 0.16f, 10, Palette.StoneLight, capBottom: true);
                b.Pop();
                b.Box(new Vector3(1.75f, 0.25f, 0.9f), new Vector3(0.5f, 0.5f, 0.25f), Palette.Wood);
            }
            else if (upgrade == UpgradePath.B)
            {
                b.Box(new Vector3(1.75f, 0.3f, 0.6f), new Vector3(0.7f, 0.45f, 0.45f), Palette.Wood);
                b.Box(new Vector3(1.75f, 0.55f, 0.6f), new Vector3(0.74f, 0.08f, 0.49f), Palette.Iron);
                b.Box(new Vector3(1.8f, 0.25f, 1.2f), new Vector3(0.45f, 0.35f, 0.35f), Palette.Rags);
            }
        }

        // ---- Holy fountain ----------------------------------------------------------------------

        private static void FountainBody(MeshBuilder b, UpgradePath upgrade)
        {
            b.Cylinder(Vector3.zero, 1.7f, 1.6f, 0.2f, 12, Palette.StoneDark);
            b.Cylinder(new Vector3(0, 0.2f, 0), 1.45f, 1.5f, 0.55f, 12, Palette.Marble);
            b.Disc(new Vector3(0, 0.68f, 0), 1.3f, 12, new Color(0.55f, 0.75f, 0.85f), 0.9f);
            b.Cylinder(new Vector3(0, 0.2f, 0), 0.35f, 0.28f, 1.4f, 8, Palette.Marble);
            b.Cylinder(new Vector3(0, 1.6f, 0), 0.6f, 0.65f, 0.15f, 10, Palette.Marble);
            // Angel statue.
            b.Cylinder(new Vector3(0, 1.75f, 0), 0.32f, 0.16f, 1.1f, 8, Palette.Marble);
            b.Sphere(new Vector3(0, 3.0f, 0), new Vector3(0.15f, 0.17f, 0.15f), 3, 6, Palette.Marble);
            b.Torus(new Vector3(0, 3.3f, 0), 0.17f, 0.025f, 12, 4, Palette.Holy, 3f);
            b.Beam(new Vector3(0.15f, 2.6f, 0.05f), new Vector3(0.05f, 2.75f, 0.25f), 0.05f, 0.04f, 4, Palette.Marble);
            b.Beam(new Vector3(-0.15f, 2.6f, 0.05f), new Vector3(-0.05f, 2.75f, 0.25f), 0.05f, 0.04f, 4, Palette.Marble);
            foreach (float side in new[] { 1f, -1f })
            {
                b.Push(new Vector3(side * 0.12f, 2.55f, -0.15f), Quaternion.Euler(0, side * -25f, side * -20f));
                Vector3 p0 = new Vector3(0, 0.1f, 0), p1 = new Vector3(side * 0.75f, 0.55f, -0.1f);
                Vector3 p2 = new Vector3(side * 0.95f, -0.2f, -0.15f), p3 = new Vector3(side * 0.25f, -0.75f, -0.05f);
                b.Quad(p0, p1, p2, p3, Vector3.back, Palette.Marble);
                b.Quad(p0, p1, p2, p3, Vector3.forward, Palette.Marble);
                b.Pop();
            }

            if (upgrade == UpgradePath.A)
            {
                var rng = new Rng(5);
                for (int i = 0; i < 10; i++)
                {
                    float a = i * 36f * Mathf.Deg2Rad;
                    Vector3 p = new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * 1.75f;
                    p.y = 0.2f;
                    float h = rng.Range(0.3f, 0.6f);
                    b.Beam(p, p + Vector3.up * h, 0.03f, 0.01f, 3, Palette.Moss);
                    b.Sphere(p + Vector3.up * h, Vector3.one * 0.08f, 2, 4, new Color(0.7f, 1f, 0.6f), 1.5f);
                }
            }
            else if (upgrade == UpgradePath.B)
            {
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f;
                    b.Push(Quaternion.Euler(0, a, 0) * new Vector3(0, 0.2f, 1.75f), Quaternion.Euler(15f, a, 10f));
                    b.Cylinder(Vector3.zero, 0.12f, 0f, 0.9f, 4, new Color(0.85f, 0.9f, 1f), 1.6f);
                    b.Pop();
                }
            }
        }

        // ---- Executor ---------------------------------------------------------------------------

        private static void ExecutorBody(MeshBuilder b, UpgradePath upgrade)
        {
            Plinth(b, 1.65f, 0.5f);
            b.Cylinder(new Vector3(0, 0.55f, 0), 0.7f, 0.6f, 0.4f, 8, Palette.Iron);
            if (upgrade != UpgradePath.A) return;
            for (int i = 0; i < 4; i++)
            {
                b.Push(Vector3.zero, Yaw(i * 90f + 45f));
                b.Beam(new Vector3(0, 0.5f, 1.45f), new Vector3(0, 1.9f, 1.45f), 0.05f, 0.04f, 4, Palette.Iron);
                b.Sphere(new Vector3(0, 2.0f, 1.45f), new Vector3(0.14f, 0.16f, 0.15f), 3, 5, Palette.Bone);
                b.Box(new Vector3(-0.05f, 2.02f, 1.58f), new Vector3(0.04f, 0.04f, 0.03f), Palette.Blood, 1.5f);
                b.Box(new Vector3(0.05f, 2.02f, 1.58f), new Vector3(0.04f, 0.04f, 0.03f), Palette.Blood, 1.5f);
                b.Pop();
            }
        }

        private static void ExecutorTurret(MeshBuilder b, UpgradePath upgrade)
        {
            // A heavy ballista firing toward +Z.
            float length = upgrade == UpgradePath.B ? 3.2f : 2.6f;
            b.Box(new Vector3(0, 0.15f, 0), new Vector3(0.9f, 0.3f, 1.0f), Palette.WoodDark);
            b.Box(new Vector3(0, 0.45f, 0.2f), new Vector3(0.35f, 0.3f, length), Palette.Wood);
            b.Box(new Vector3(0, 0.62f, 0.2f), new Vector3(0.12f, 0.05f, length), Palette.Iron);
            foreach (float side in new[] { 1f, -1f })
            {
                b.Beam(new Vector3(side * 0.15f, 0.5f, 1.1f), new Vector3(side * 1.1f, 0.5f, 0.75f), 0.1f, 0.07f, 4, Palette.WoodDark);
                b.Beam(new Vector3(side * 1.1f, 0.5f, 0.75f), new Vector3(side * 1.45f, 0.5f, 0.2f), 0.07f, 0.05f, 4, Palette.WoodDark);
                b.Beam(new Vector3(side * 1.45f, 0.5f, 0.2f), new Vector3(0, 0.55f, -0.75f), 0.015f, 0.015f, 3, Palette.Bone);
            }
            b.Beam(new Vector3(0, 0.7f, -0.7f), new Vector3(0, 0.7f, 1.4f), 0.06f, 0.06f, 5, Palette.Wood);
            b.Push(new Vector3(0, 0.7f, 1.4f), Quaternion.Euler(90f, 0, 0));
            b.Cone(Vector3.zero, 0.12f, 0.4f, 4, Palette.Iron);
            b.Pop();
            b.Cylinder(new Vector3(0.55f, 0.35f, -0.55f), 0.18f, 0.18f, 0.25f, 6, Palette.Iron);
            if (upgrade == UpgradePath.A)
                Pennant(b, new Vector3(-0.45f, 0.3f, -0.45f), 1.4f, Palette.Blood);
        }

        // ---- Central tower, ruins and racks ----------------------------------------------------

        public static Mesh CentralTower() => Cached("CentralTower", b =>
        {
            b.Box(new Vector3(0, 0.2f, 0), new Vector3(7.4f, 0.4f, 7.4f), Palette.StoneDark);
            b.Box(new Vector3(0, 0.55f, 0), new Vector3(6.8f, 0.3f, 6.8f), Palette.Stone);
            b.Box(new Vector3(0, 5.4f, 0), new Vector3(5.6f, 9.4f, 5.6f), Palette.Stone);
            b.Box(new Vector3(0, 10.1f, 0), new Vector3(6.0f, 0.3f, 6.0f), Palette.StoneLight);

            for (int corner = 0; corner < 4; corner++)
            {
                b.Push(Vector3.zero, Yaw(corner * 90f + 45f));
                b.Box(new Vector3(0, 3.2f, 3.9f), new Vector3(1.0f, 6.0f, 1.0f), Palette.StoneDark);
                b.Box(new Vector3(0, 7.2f, 3.75f), new Vector3(0.85f, 2.2f, 0.8f), Palette.StoneDark);
                b.Cone(new Vector3(0, 8.3f, 3.75f), 0.6f, 1.6f, 4, Palette.Slate, angleOffset: 45f);
                b.Pop();
            }

            for (int side = 0; side < 4; side++)
            {
                b.Push(Vector3.zero, Yaw(side * 90f));
                b.PointedArch(new Vector3(0, 6.4f, 2.83f), 1.4f, 2.8f, 0.1f, new Color(1f, 0.35f, 0.25f), 1.1f);
                b.Box(new Vector3(0, 7.5f, 2.87f), new Vector3(0.1f, 2.0f, 0.06f), Palette.Iron);
                b.Box(new Vector3(0, 7.6f, 2.87f), new Vector3(1.1f, 0.1f, 0.06f), Palette.Iron);
                b.PointedArch(new Vector3(-1.6f, 3.6f, 2.83f), 0.7f, 1.6f, 0.1f, Palette.Ember, 1.0f);
                b.PointedArch(new Vector3(1.6f, 3.6f, 2.83f), 0.7f, 1.6f, 0.1f, Palette.Ember, 1.0f);
                b.Pop();
            }

            b.PointedArch(new Vector3(0, 0.7f, 2.86f), 2.2f, 3.4f, 0.1f, Palette.StoneDark);
            b.PointedArch(new Vector3(0, 0.7f, 2.92f), 1.8f, 3.0f, 0.1f, Palette.WoodDark);
            b.Box(new Vector3(0, 1.8f, 3.0f), new Vector3(1.8f, 0.1f, 0.06f), Palette.Iron);
            Lantern(b, new Vector3(1.5f, 2.8f, 3.1f), 0.3f);
            Lantern(b, new Vector3(-1.5f, 2.8f, 3.1f), 0.3f);

            // Belfry.
            b.Box(new Vector3(0, 10.4f, 0), new Vector3(4.6f, 0.3f, 4.6f), Palette.StoneDark);
            for (int corner = 0; corner < 4; corner++)
            {
                b.Push(Vector3.zero, Yaw(corner * 90f + 45f));
                b.Box(new Vector3(0, 12.2f, 2.85f), new Vector3(0.9f, 3.6f, 0.9f), Palette.Stone);
                b.Pop();
            }
            b.Box(new Vector3(0, 14.1f, 0), new Vector3(4.8f, 0.4f, 4.8f), Palette.StoneLight);
            b.Cylinder(new Vector3(0, 11.0f, 0), 0.9f, 0.5f, 1.4f, 8, Palette.Gold, 0.15f);
            b.Box(new Vector3(0, 12.6f, 0), new Vector3(1.6f, 0.15f, 0.15f), Palette.WoodDark);

            // Spire.
            b.Cone(new Vector3(0, 14.3f, 0), 2.9f, 6.8f, 4, Palette.Slate, angleOffset: 45f);
            for (int corner = 0; corner < 4; corner++)
            {
                b.Push(Vector3.zero, Yaw(corner * 90f + 45f));
                b.Cylinder(new Vector3(0, 14.3f, 2.7f), 0.3f, 0.3f, 0.9f, 4, Palette.Stone, angleOffset: 45f);
                b.Cone(new Vector3(0, 15.2f, 2.7f), 0.38f, 1.5f, 4, Palette.Slate, angleOffset: 45f);
                b.Pop();
            }
            b.Box(new Vector3(0, 21.6f, 0), new Vector3(0.12f, 1.4f, 0.12f), Palette.Iron);
            b.Box(new Vector3(0, 21.9f, 0), new Vector3(0.75f, 0.12f, 0.12f), Palette.Iron);
        });

        public static Mesh Ruin(int variant) => Cached($"Ruin.{variant}", b =>
        {
            var rng = new Rng(300 + variant);
            b.Cylinder(Vector3.zero, 1.7f, 1.6f, 0.2f, 8, Palette.StoneDark, angleOffset: rng.Range(0f, 45f));
            for (int side = 0; side < 4; side++)
            {
                if (rng.Chance(0.25f)) continue;
                b.Push(Vector3.zero, Yaw(side * 90f + rng.Range(-5f, 5f)));
                int blocks = rng.Range(2, 5);
                for (int i = 0; i < blocks; i++)
                {
                    float height = rng.Range(0.3f, 1.8f) * (1f - i * 0.15f);
                    b.Box(new Vector3(-1.0f + i * 0.55f, height * 0.5f + 0.2f, 1.3f), new Vector3(0.5f, height, 0.4f),
                        rng.Vary(Palette.Stone, 0.15f));
                }
                b.Pop();
            }
            for (int i = 0; i < 9; i++)
            {
                Vector3 p = new Vector3(rng.Range(-1.6f, 1.6f), 0.2f, rng.Range(-1.6f, 1.6f));
                b.Box(p, new Vector3(rng.Range(0.2f, 0.5f), rng.Range(0.15f, 0.35f), rng.Range(0.2f, 0.5f)),
                    Quaternion.Euler(rng.Range(-20f, 20f), rng.Range(0f, 90f), rng.Range(-20f, 20f)), rng.Vary(Palette.StoneDark, 0.15f));
            }
            b.Beam(new Vector3(-1.2f, 0.25f, -0.6f), new Vector3(1.0f, 0.9f, 0.4f), 0.1f, 0.09f, 4, Palette.WoodDark);
            b.Box(new Vector3(rng.Range(-0.6f, 0.6f), 0.22f, rng.Range(-0.6f, 0.6f)), new Vector3(0.9f, 0.05f, 0.7f), Palette.Moss);
        });

        /// <summary>A wooden rack the trooper takes weapons from. Slots run along X.</summary>
        public static Mesh WeaponRack() => Cached("WeaponRack", b =>
        {
            b.Box(new Vector3(-1.0f, 0.65f, 0), new Vector3(0.1f, 1.3f, 0.1f), Palette.WoodDark);
            b.Box(new Vector3(1.0f, 0.65f, 0), new Vector3(0.1f, 1.3f, 0.1f), Palette.WoodDark);
            b.Box(new Vector3(0, 1.25f, -0.05f), new Vector3(2.15f, 0.1f, 0.12f), Palette.Wood);
            b.Box(new Vector3(0, 0.5f, -0.05f), new Vector3(2.15f, 0.08f, 0.1f), Palette.Wood);
            b.Box(new Vector3(0, 0.04f, 0), new Vector3(2.3f, 0.08f, 0.5f), Palette.WoodDark);
            b.Cone(new Vector3(-1.0f, 1.3f, 0), 0.09f, 0.18f, 4, Palette.Iron);
            b.Cone(new Vector3(1.0f, 1.3f, 0), 0.09f, 0.18f, 4, Palette.Iron);
        });
    }
}
