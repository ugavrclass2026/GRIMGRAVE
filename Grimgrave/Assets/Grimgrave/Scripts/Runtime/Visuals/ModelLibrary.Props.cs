using UnityEngine;

namespace Grimgrave.Visuals
{
    public static partial class ModelLibrary
    {
        public const int TreeVariants = 6;
        public const int TombstoneVariants = 4;

        // ---- Forest -----------------------------------------------------------------------------

        /// <summary>Even variants are gaunt pines, odd variants are dead, twisted oaks.</summary>
        public static Mesh Tree(int variant) => Cached($"Tree.{variant}", b =>
        {
            var rng = new Rng(1000 + variant * 31);
            if (variant % 2 == 0) Pine(b, rng);
            else DeadTree(b, rng);
        });

        private static void Pine(MeshBuilder b, Rng rng)
        {
            float height = rng.Range(9f, 14f);
            b.Beam(Vector3.zero, Vector3.up * height * 0.35f, 0.32f, 0.25f, 5, Palette.DeadBark);
            int tiers = rng.Range(4, 6);
            for (int i = 0; i < tiers; i++)
            {
                float t = i / (float)tiers;
                float radius = Mathf.Lerp(2.6f, 0.9f, t) * rng.Range(0.85f, 1.1f);
                float y = height * (0.2f + t * 0.62f);
                b.Cone(new Vector3(rng.Range(-0.1f, 0.1f), y, rng.Range(-0.1f, 0.1f)), radius, height * 0.32f, 6,
                    rng.Vary(Palette.Pine, 0.15f), angleOffset: rng.Range(0f, 60f));
            }
        }

        private static void DeadTree(MeshBuilder b, Rng rng)
        {
            float height = rng.Range(5f, 8f);
            Vector3 lean = new Vector3(rng.Range(-0.6f, 0.6f), height, rng.Range(-0.6f, 0.6f));
            b.Beam(Vector3.zero, lean, 0.38f, 0.12f, 6, Palette.DeadBark);
            for (int i = 0; i < 4; i++)
                b.Beam(new Vector3(0, 0.2f, 0), Quaternion.Euler(0, i * 90f + rng.Range(-20f, 20f), 0) * new Vector3(0.9f, -0.15f, 0), 0.16f, 0.04f, 4, Palette.DeadBark);
            Branch(b, rng, lean * 0.55f, lean.normalized, 2.6f, 0.13f, 3);
            Branch(b, rng, lean * 0.8f, lean.normalized, 2.0f, 0.1f, 2);
        }

        private static void Branch(MeshBuilder b, Rng rng, Vector3 start, Vector3 parentDirection, float length, float radius, int depth)
        {
            int count = depth > 1 ? 3 : 2;
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = (parentDirection * 0.6f + new Vector3(rng.Range(-1f, 1f), rng.Range(0.1f, 0.8f), rng.Range(-1f, 1f))).normalized;
                Vector3 end = start + direction * length * rng.Range(0.7f, 1.1f);
                b.Beam(start, end, radius, radius * 0.35f, 4, Palette.DeadBark);
                if (depth > 1) Branch(b, rng, end, direction, length * 0.6f, radius * 0.5f, depth - 1);
            }
        }

        // ---- Graveyard --------------------------------------------------------------------------

        public static Mesh Tombstone(int variant) => Cached($"Tombstone.{variant}", b =>
        {
            var rng = new Rng(2000 + variant);
            Color stone = rng.Vary(Palette.StoneLight, 0.12f);
            b.Box(new Vector3(0, 0.06f, 0), new Vector3(0.8f, 0.12f, 0.45f), Palette.StoneDark);
            switch (variant % TombstoneVariants)
            {
                case 0:
                    b.Box(new Vector3(0, 0.5f, 0), new Vector3(0.6f, 0.8f, 0.14f), stone);
                    b.Push(new Vector3(0, 0.9f, 0), Quaternion.Euler(90, 0, 0));
                    b.Cylinder(new Vector3(0, -0.07f, 0), 0.3f, 0.3f, 0.14f, 8, stone, capBottom: true);
                    b.Pop();
                    break;
                case 1:
                    b.Box(new Vector3(0, 0.65f, 0), new Vector3(0.16f, 1.2f, 0.14f), stone);
                    b.Box(new Vector3(0, 0.92f, 0), new Vector3(0.62f, 0.16f, 0.14f), stone);
                    break;
                case 2:
                    b.Cylinder(new Vector3(0, 0.12f, 0), 0.22f, 0.14f, 1.5f, 4, stone, angleOffset: 45f);
                    b.Cone(new Vector3(0, 1.62f, 0), 0.16f, 0.3f, 4, stone, angleOffset: 45f);
                    break;
                default:
                    b.Box(new Vector3(0, 0.6f, 0), new Vector3(0.18f, 1.1f, 0.14f), stone);
                    b.Box(new Vector3(0, 0.9f, 0), new Vector3(0.6f, 0.16f, 0.14f), stone);
                    b.Push(new Vector3(0, 0.9f, 0), Quaternion.Euler(90, 0, 0));
                    b.Torus(Vector3.zero, 0.2f, 0.035f, 10, 4, stone);
                    b.Pop();
                    break;
            }
            if (rng.Chance(0.5f))
                b.Box(new Vector3(rng.Range(-0.2f, 0.2f), 0.13f, 0.12f), new Vector3(0.3f, 0.03f, 0.2f), Palette.Moss);
        });

        /// <summary>A grave mound of turned earth placed in front of a tombstone.</summary>
        public static Mesh GraveMound() => Cached("GraveMound", b =>
        {
            b.Sphere(new Vector3(0, 0, 0), new Vector3(0.45f, 0.14f, 0.95f), 3, 6, Palette.Dirt);
        });

        /// <summary>A 3 m run of wrought iron fence along +X.</summary>
        public static Mesh FenceSection() => Cached("Fence", b =>
        {
            b.Box(new Vector3(0, 0.9f, 0), new Vector3(0.22f, 1.8f, 0.22f), Palette.StoneDark);
            b.Cone(new Vector3(0, 1.8f, 0), 0.18f, 0.25f, 4, Palette.Stone, angleOffset: 45f);
            b.Box(new Vector3(1.5f, 0.35f, 0), new Vector3(3f, 0.05f, 0.05f), Palette.Iron);
            b.Box(new Vector3(1.5f, 1.25f, 0), new Vector3(3f, 0.05f, 0.05f), Palette.Iron);
            for (int i = 1; i < 12; i++)
            {
                float x = i * 0.25f;
                b.Box(new Vector3(x, 0.75f, 0), new Vector3(0.035f, 1.5f, 0.035f), Palette.Iron);
                b.Cone(new Vector3(x, 1.5f, 0), 0.05f, 0.14f, 4, Palette.Iron);
            }
        });

        public static Mesh LanternPost() => Cached("LanternPost", b =>
        {
            b.Box(new Vector3(0, 0.1f, 0), new Vector3(0.35f, 0.2f, 0.35f), Palette.StoneDark);
            b.Beam(Vector3.up * 0.2f, Vector3.up * 2.6f, 0.06f, 0.05f, 6, Palette.Iron);
            b.Beam(Vector3.up * 2.5f, new Vector3(0, 2.6f, 0.45f), 0.035f, 0.035f, 4, Palette.Iron);
            Lantern(b, new Vector3(0, 2.15f, 0.45f), 0.28f);
        });

        public static Mesh Crypt() => Cached("Crypt", b =>
        {
            b.Box(new Vector3(0, 0.2f, 0), new Vector3(4.4f, 0.4f, 5.4f), Palette.StoneDark);
            b.Box(new Vector3(0, 1.7f, -0.3f), new Vector3(3.6f, 2.6f, 4.2f), Palette.Stone);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -1.4f : 1.4f;
                b.Cylinder(new Vector3(x, 0.4f, 2.1f), 0.22f, 0.2f, 2.6f, 8, Palette.Marble);
            }
            b.Box(new Vector3(0, 3.1f, 0.1f), new Vector3(4.0f, 0.3f, 5.0f), Palette.StoneLight);
            b.Push(new Vector3(0, 3.25f, 0.1f));
            b.Box(new Vector3(0, 0.55f, -1.35f), new Vector3(4.1f, 0.12f, 2.9f), Quaternion.Euler(-24f, 0, 0), Palette.Slate);
            b.Box(new Vector3(0, 0.55f, 1.35f), new Vector3(4.1f, 0.12f, 2.9f), Quaternion.Euler(24f, 0, 0), Palette.Slate);
            b.Pop();
            b.Triangle(new Vector3(-2f, 3.25f, 2.55f), new Vector3(2f, 3.25f, 2.55f), new Vector3(0, 4.45f, 2.55f), Vector3.forward, Palette.StoneLight);
            b.Triangle(new Vector3(-2f, 3.25f, -2.35f), new Vector3(2f, 3.25f, -2.35f), new Vector3(0, 4.45f, -2.35f), Vector3.back, Palette.StoneLight);
            b.PointedArch(new Vector3(0, 0.4f, 1.82f), 1.3f, 2.3f, 0.06f, new Color(0.04f, 0.04f, 0.05f));
            b.Box(new Vector3(0, 4.7f, 2.55f), new Vector3(0.1f, 0.6f, 0.1f), Palette.Iron);
            b.Box(new Vector3(0, 4.8f, 2.55f), new Vector3(0.35f, 0.08f, 0.1f), Palette.Iron);
            b.Box(new Vector3(0, 1.0f, 1.86f), new Vector3(0.6f, 0.2f, 0.05f), Palette.Cursed, 0.5f);
        });

        public static Mesh Rock(int variant) => Cached($"Rock.{variant}", b =>
        {
            var rng = new Rng(3000 + variant);
            for (int i = 0; i < 3; i++)
                b.Sphere(new Vector3(rng.Range(-0.3f, 0.3f), 0.1f, rng.Range(-0.3f, 0.3f)),
                    new Vector3(rng.Range(0.3f, 0.7f), rng.Range(0.2f, 0.45f), rng.Range(0.3f, 0.6f)), 2, 5, rng.Vary(Palette.StoneDark, 0.15f));
        });

        public static Mesh DeadShrub(int variant) => Cached($"Shrub.{variant}", b =>
        {
            var rng = new Rng(4000 + variant);
            for (int i = 0; i < 7; i++)
            {
                Vector3 tip = new Vector3(rng.Range(-0.5f, 0.5f), rng.Range(0.3f, 0.8f), rng.Range(-0.5f, 0.5f));
                b.Beam(Vector3.zero, tip, 0.025f, 0.005f, 3, rng.Vary(Palette.GrassDry, 0.2f));
            }
        });

        public static Mesh Skull() => Cached("Skull", b =>
        {
            b.Sphere(new Vector3(0, 0.1f, 0), new Vector3(0.1f, 0.09f, 0.12f), 3, 6, Palette.Bone);
            b.Box(new Vector3(0, 0.04f, 0.07f), new Vector3(0.09f, 0.05f, 0.06f), Palette.Bone);
            b.Box(new Vector3(-0.035f, 0.1f, 0.11f), new Vector3(0.03f, 0.03f, 0.01f), new Color(0.05f, 0.04f, 0.04f));
            b.Box(new Vector3(0.035f, 0.1f, 0.11f), new Vector3(0.03f, 0.03f, 0.01f), new Color(0.05f, 0.04f, 0.04f));
        });

        // ---- Map markers ------------------------------------------------------------------------

        /// <summary>A banner on a spike marking where a wave will emerge (field scale).</summary>
        public static Mesh WaveBanner() => Cached("WaveBanner", b =>
        {
            b.Cylinder(Vector3.zero, 1.2f, 1.0f, 0.4f, 8, Palette.Iron);
            b.Beam(Vector3.zero, Vector3.up * 8f, 0.2f, 0.12f, 5, Palette.WoodDark);
            b.Quad(new Vector3(0, 7.8f, 0), new Vector3(0, 4.2f, 0), new Vector3(3.8f, 4.8f, 0), new Vector3(3.8f, 7.6f, 0), Vector3.forward, Palette.Blood);
            b.Quad(new Vector3(0, 7.8f, 0), new Vector3(0, 4.2f, 0), new Vector3(3.8f, 4.8f, 0), new Vector3(3.8f, 7.6f, 0), Vector3.back, Palette.Blood);
            b.Sphere(new Vector3(1.9f, 6.2f, 0), new Vector3(0.6f, 0.65f, 0.15f), 3, 6, Palette.Bone);
        });

        /// <summary>The trooper as a board-game piece (field scale).</summary>
        public static Mesh TrooperPawn() => Cached("TrooperPawn", b =>
        {
            b.Cylinder(Vector3.zero, 0.75f, 0.7f, 0.25f, 10, Palette.Gold, 0.4f);
            b.Cylinder(new Vector3(0, 0.25f, 0), 0.5f, 0.3f, 1.3f, 8, Palette.Holy, 0.6f);
            b.Sphere(new Vector3(0, 1.85f, 0), Vector3.one * 0.33f, 3, 8, Palette.Holy, 0.6f);
            b.Box(new Vector3(0, 1.5f, 0.45f), new Vector3(0.12f, 0.12f, 0.5f), Palette.Holy, 0.6f);
        });

        /// <summary>A gentle conical beacon used by pings and objectives (unit size, glow only).</summary>
        public static Mesh Beacon() => Cached("Beacon", b =>
        {
            b.Cylinder(Vector3.zero, 0.5f, 0.15f, 1f, 12, Color.white, capTop: false);
        });

        public static Mesh UnitRing() => Cached("UnitRing", b => b.FlatRing(Vector3.zero, 0.92f, 1f, 48, Color.white));

        /// <summary>A unit-radius ring only a few centimetres wide at the radii it's used at (range markers).</summary>
        public static Mesh ThinRing() => Cached("ThinRing", b => b.FlatRing(Vector3.zero, 0.985f, 1f, 96, Color.white));

        public static Mesh UnitDisc() => Cached("UnitDisc", b => b.Disc(Vector3.zero, 1f, 32, Color.white));

        public static Mesh UnitQuad() => Cached("UnitQuad", b =>
            b.Quad(new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0),
                Vector3.back, Color.white));

        public static Mesh UnitCube() => Cached("UnitCube", b => b.Box(Vector3.zero, Vector3.one, Color.white));

        public static Mesh UnitSphere() => Cached("UnitSphere", b => b.Sphere(Vector3.zero, Vector3.one * 0.5f, 6, 12, Color.white));

        /// <summary>A unit-diameter rod from the origin up to y = 1, for stretching between two points.</summary>
        public static Mesh UnitRod() => Cached("UnitRod", b => b.Cylinder(Vector3.zero, 0.5f, 0.5f, 1f, 8, Color.white, 0f, true, true));
    }
}
