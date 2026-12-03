using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.World
{
    /// <summary>
    /// Generates the battlefield scenery: a churchyard of graves and lanterns ringed by a dead, fog-choked forest.
    /// Every tree, grave and prop is its own object, grouped by kind, so the baked scene can be edited by hand;
    /// static batching merges them again in builds.
    /// </summary>
    public static class FieldBuilder
    {
        private const float GroundExtent = 95f;
        private const int GroundResolution = 96;
        private const int TreeCount = 520;

        public static GameObject Build(Transform parent)
        {
            var field = VisualFactory.CreateEmpty("Field Scenery", parent, Layers.Field);
            var random = new System.Random(4242);

            VisualFactory.CreateMesh("Ground", BuildGround(), field.transform, VisualFactory.Assets.ground, Layers.Field);
            BuildChapel(field.transform);
            BuildForest(Group(field, "Forest"), random);
            BuildGraves(Group(field, "Graves"), random);
            BuildProps(Group(field, "Props"), random);
            BuildFence(Group(field, "Fence"), random);
            BuildCrypts(Group(field, "Crypts"));
            BuildLanterns(Group(field, "Lanterns"));

            var atmosphere = Group(field, "Atmosphere");
            Effects.CreateAttached(EffectKind.GroundFog, atmosphere, Vector3.up * 0.3f);
            Effects.CreateAttached(EffectKind.Fireflies, atmosphere, Vector3.up * 1.5f);
            return field;
        }

        private static Transform Group(GameObject parent, string name) =>
            VisualFactory.CreateEmpty(name, parent.transform, Layers.Field).transform;

        private static GameObject Place(Transform parent, string name, Mesh mesh, Vector3 position, Quaternion rotation, float scale = 1f)
        {
            var go = VisualFactory.CreateMesh(name, mesh, parent, null, Layers.Field);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        // ---- Ground -----------------------------------------------------------------------------

        private static Mesh BuildGround()
        {
            int n = GroundResolution;
            var vertices = new Vector3[(n + 1) * (n + 1)];
            var colors = new Color[vertices.Length];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[n * n * 6];

            for (int z = 0; z <= n; z++)
            for (int x = 0; x <= n; x++)
            {
                int i = z * (n + 1) + x;
                float px = Mathf.Lerp(-GroundExtent, GroundExtent, x / (float)n);
                float pz = Mathf.Lerp(-GroundExtent, GroundExtent, z / (float)n);
                vertices[i] = new Vector3(px, 0f, pz);
                normals[i] = Vector3.up;
                colors[i] = GroundColor(px, pz).linear;
            }

            int t = 0;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int i = z * (n + 1) + x;
                triangles[t++] = i;
                triangles[t++] = i + n + 1;
                triangles[t++] = i + 1;
                triangles[t++] = i + 1;
                triangles[t++] = i + n + 1;
                triangles[t++] = i + n + 2;
            }

            var mesh = new Mesh { name = "Ground", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Color GroundColor(float x, float z)
        {
            float noise = Mathf.PerlinNoise(x * 0.07f + 13f, z * 0.07f + 7f);
            float fine = Mathf.PerlinNoise(x * 0.31f + 3f, z * 0.31f + 11f);
            Color color = Color.Lerp(Palette.Grass, Palette.GrassDry, noise * 0.8f + fine * 0.2f);

            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float forest = Mathf.InverseLerp(FieldLayout.HalfSize - 2f, FieldLayout.HalfSize + 8f, edge);
            color = Color.Lerp(color, new Color(0.09f, 0.08f, 0.07f), forest * 0.8f);

            // Worn paths: a cross toward each side and a ring around the chapel.
            float cross = Mathf.Min(Mathf.Abs(x), Mathf.Abs(z));
            float pathWidth = 1.6f + Mathf.PerlinNoise(x * 0.2f, z * 0.2f) * 0.8f;
            float onCross = 1f - Mathf.SmoothStep(0f, 1f, (cross - pathWidth) / 1.2f);
            float ring = Mathf.Abs(Mathf.Sqrt(x * x + z * z) - 7f);
            float onRing = 1f - Mathf.SmoothStep(0f, 1f, (ring - 1.1f) / 1f);
            float path = Mathf.Clamp01(Mathf.Max(onCross, onRing)) * (1f - forest);
            color = Color.Lerp(color, Palette.Dirt, path * 0.85f);

            float moss = Mathf.PerlinNoise(x * 0.15f + 40f, z * 0.15f + 40f);
            color = Color.Lerp(color, Palette.Moss * 0.7f, Mathf.Clamp01((moss - 0.62f) * 3f) * 0.5f);
            return color;
        }

        // ---- Chapel -----------------------------------------------------------------------------

        private static void BuildChapel(Transform parent)
        {
            var chapel = VisualFactory.CreateMesh("Chapel (keep at origin)", ModelLibrary.CentralTower(), parent, null, Layers.Field);
            AddLight(chapel.transform, new Vector3(0f, 3f, 4.2f), Palette.Candle, 9f, 2.5f, "Door Light");
            AddLight(chapel.transform, new Vector3(0f, 7f, 0f), new Color(1f, 0.45f, 0.3f), 14f, 1.6f, "Window Glow");
        }

        // ---- Forest -----------------------------------------------------------------------------

        private static void BuildForest(Transform parent, System.Random random)
        {
            var placed = new System.Collections.Generic.List<Vector2>();
            int attempts = 0;
            while (placed.Count < TreeCount && attempts++ < 6000)
            {
                float x = Range(random, -FieldLayout.ForestOuter - 18f, FieldLayout.ForestOuter + 18f);
                float z = Range(random, -FieldLayout.ForestOuter - 18f, FieldLayout.ForestOuter + 18f);
                float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                if (edge < FieldLayout.ForestInner) continue;
                // The treeline thins near the field so enemies visibly emerge from it.
                if (edge < FieldLayout.ForestInner + 4f && random.NextDouble() < 0.5) continue;

                var point = new Vector2(x, z);
                bool crowded = false;
                foreach (var other in placed)
                    if ((other - point).sqrMagnitude < 9f) { crowded = true; break; }
                if (crowded) continue;
                placed.Add(point);

                int variant = random.Next(ModelLibrary.TreeVariants);
                Place(parent, variant % 2 == 0 ? "Pine" : "Dead Tree", ModelLibrary.Tree(variant), new Vector3(x, 0f, z),
                    Quaternion.Euler(0f, Range(random, 0f, 360f), 0f), Range(random, 0.8f, 1.3f));
            }

            // A dark wall of distant trunks so the fog never reveals the edge of the world.
            var backdrop = new MeshBuilder();
            backdrop.Cylinder(Vector3.zero, 92f, 92f, 26f, 48, new Color(0.04f, 0.05f, 0.06f), capTop: false);
            var backdropMesh = backdrop.Build("Backdrop");
            var inverted = backdropMesh.triangles;
            for (int i = 0; i < inverted.Length; i += 3) (inverted[i], inverted[i + 1]) = (inverted[i + 1], inverted[i]);
            backdropMesh.triangles = inverted;
            VisualFactory.CreateMesh("Backdrop", backdropMesh, parent, VisualFactory.Assets.litPlain, Layers.Field);
        }

        // ---- Graveyard --------------------------------------------------------------------------

        /// <summary>True where scenery will not crowd the chapel, the paths or a ruin.</summary>
        private static bool IsClear(Vector3 p, float margin)
        {
            if (p.magnitude < 9f) return false;
            if (Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 3.2f) return false;
            foreach (var ruin in FieldLayout.DefaultRuins())
                if ((ruin.position - p).magnitude < margin) return false;
            return true;
        }

        private static void BuildGraves(Transform parent, System.Random random)
        {
            // Rows of graves in each quadrant, with gaps and the odd tilted stone.
            for (int quadrant = 0; quadrant < 4; quadrant++)
            {
                float sx = quadrant % 2 == 0 ? 1f : -1f;
                float sz = quadrant < 2 ? 1f : -1f;
                for (int row = 0; row < 5; row++)
                for (int column = 0; column < 7; column++)
                {
                    if (random.NextDouble() < 0.4) continue;
                    var p = new Vector3(sx * (7f + column * 2.6f + Range(random, -0.4f, 0.4f)), 0f,
                        sz * (8f + row * 3.4f + Range(random, -0.3f, 0.3f)));
                    if (!IsClear(p, 4.5f) || !FieldLayout.IsInside(p, 2f)) continue;
                    var rotation = Quaternion.Euler(Range(random, -8f, 8f), (sz > 0 ? 180f : 0f) + Range(random, -10f, 10f), Range(random, -8f, 8f));
                    var stone = Place(parent, "Grave", ModelLibrary.Tombstone(random.Next(ModelLibrary.TombstoneVariants)), p, rotation);
                    if (random.NextDouble() < 0.6)
                    {
                        var mound = Place(stone.transform, "Mound", ModelLibrary.GraveMound(), Vector3.zero, Quaternion.identity);
                        mound.transform.localPosition = new Vector3(0f, 0f, -1.1f);
                        mound.transform.localRotation = Quaternion.Euler(-rotation.eulerAngles.x, 0f, -rotation.eulerAngles.z);
                    }
                }
            }
        }

        private static void BuildProps(Transform parent, System.Random random)
        {
            for (int i = 0; i < 90; i++)
            {
                var p = new Vector3(Range(random, -FieldLayout.HalfSize - 6f, FieldLayout.HalfSize + 6f), 0f,
                    Range(random, -FieldLayout.HalfSize - 6f, FieldLayout.HalfSize + 6f));
                if (!IsClear(p, 3f)) continue;
                var rotation = Quaternion.Euler(0f, Range(random, 0f, 360f), 0f);
                float scale = Range(random, 0.7f, 1.4f);
                if (i % 3 == 0) Place(parent, "Rock", ModelLibrary.Rock(i % 5), p, rotation, scale);
                else if (i % 7 == 0) Place(parent, "Skull", ModelLibrary.Skull(), p, rotation, scale);
                else Place(parent, "Dead Shrub", ModelLibrary.DeadShrub(i % 4), p, rotation, scale);
            }
        }

        private static void BuildFence(Transform parent, System.Random random)
        {
            for (int side = 0; side < 4; side++)
            {
                var sideRotation = Quaternion.Euler(0f, side * 90f, 0f);
                for (float along = -FieldLayout.HalfSize; along < FieldLayout.HalfSize; along += 3f)
                {
                    if (random.NextDouble() < 0.35) continue;
                    Vector3 p = sideRotation * new Vector3(along, 0f, FieldLayout.HalfSize + 0.8f);
                    var lean = Quaternion.Euler(Range(random, -6f, 6f), 0f, Range(random, -4f, 4f));
                    Place(parent, "Fence", ModelLibrary.FenceSection(), p, sideRotation * lean);
                }
            }
        }

        private static void BuildCrypts(Transform parent)
        {
            for (int corner = 0; corner < 4; corner++)
            {
                Vector3 p = Quaternion.Euler(0f, corner * 90f + 45f, 0f) * new Vector3(0f, 0f, FieldLayout.HalfSize * 1.32f);
                Place(parent, "Crypt", ModelLibrary.Crypt(), p, Quaternion.LookRotation(-p));
            }
        }

        private static void BuildLanterns(Transform parent)
        {
            Vector3[] positions =
            {
                new Vector3(3f, 0f, 9.5f), new Vector3(-3f, 0f, -9.5f), new Vector3(9.5f, 0f, -3f), new Vector3(-9.5f, 0f, 3f)
            };
            foreach (var p in positions)
            {
                var post = Place(parent, "Lantern Post", ModelLibrary.LanternPost(), p, Quaternion.LookRotation(-p));
                AddLight(post.transform, new Vector3(0f, 2.3f, 0.45f), Palette.Candle, 7f, 2.2f, "Lantern Light");
            }
        }

        private static void AddLight(Transform parent, Vector3 localPosition, Color color, float range, float intensity, string name)
        {
            var go = new GameObject(name) { layer = Layers.Field };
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

        private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
    }
}
