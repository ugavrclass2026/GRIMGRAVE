using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.World
{
    /// <summary>
    /// Builds the battlefield the trooper stands in: a churchyard of graves and lanterns ringed by a dead,
    /// fog-choked forest. Static scenery is merged into a handful of meshes to keep draw calls low on Quest.
    /// </summary>
    public static class FieldBuilder
    {
        private const float GroundExtent = 95f;
        private const int GroundResolution = 96;
        private const int ForestChunks = 8;

        public static void Build(Transform root)
        {
            var field = VisualFactory.CreateEmpty("Field", root, Layers.Field).transform;
            var random = new System.Random(4242);

            var ground = VisualFactory.CreateMesh("Ground", BuildGround(), field, VisualFactory.Assets.ground, Layers.Field);
            ground.GetComponent<MeshRenderer>().sharedMaterial = VisualFactory.Assets.ground;

            BuildForest(field, random);
            BuildGraveyard(field, random);
            BuildLights(field);

            Effects.CreateAttached(EffectKind.GroundFog, field, Vector3.up * 0.3f);
            Effects.CreateAttached(EffectKind.Fireflies, field, Vector3.up * 1.5f);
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

        // ---- Forest -----------------------------------------------------------------------------

        private static void BuildForest(Transform parent, System.Random random)
        {
            var chunks = new MeshBuilder[ForestChunks];
            for (int i = 0; i < ForestChunks; i++) chunks[i] = new MeshBuilder();

            var placed = new List<Vector2>();
            int attempts = 0;
            while (placed.Count < 520 && attempts++ < 6000)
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
                float angle = Mathf.Atan2(z, x);
                int chunk = Mathf.Clamp(Mathf.FloorToInt((angle + Mathf.PI) / (Mathf.PI * 2f) * ForestChunks), 0, ForestChunks - 1);
                float scale = Range(random, 0.8f, 1.3f);
                var transform = Matrix4x4.TRS(new Vector3(x, 0f, z), Quaternion.Euler(0f, Range(random, 0f, 360f), 0f), Vector3.one * scale);
                chunks[chunk].Append(ModelLibrary.Tree(variant), transform);
            }

            for (int i = 0; i < ForestChunks; i++)
                VisualFactory.CreateMesh($"Forest {i}", chunks[i].Build($"Forest {i}"), parent, null, Layers.Field);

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

        private static void BuildGraveyard(Transform parent, System.Random random)
        {
            var graves = new MeshBuilder();
            var ruins = FieldLayout.RuinPositions();

            bool Clear(Vector3 p, float margin)
            {
                if (p.magnitude < 9f) return false;
                if (Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 3.2f) return false;
                foreach (var ruin in ruins)
                    if ((ruin - p).magnitude < margin) return false;
                return true;
            }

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
                    if (!Clear(p, 4.5f) || !FieldLayout.IsInside(p, 2f)) continue;
                    var rotation = Quaternion.Euler(Range(random, -8f, 8f), (sz > 0 ? 180f : 0f) + Range(random, -10f, 10f), Range(random, -8f, 8f));
                    graves.Append(ModelLibrary.Tombstone(random.Next(ModelLibrary.TombstoneVariants)), Matrix4x4.TRS(p, rotation, Vector3.one));
                    if (random.NextDouble() < 0.6)
                        graves.Append(ModelLibrary.GraveMound(), Matrix4x4.TRS(p + rotation * new Vector3(0, 0, 1.1f) * -Mathf.Sign(sz), rotation, Vector3.one));
                }
            }

            // Scattered rocks, shrubs and bones.
            for (int i = 0; i < 90; i++)
            {
                var p = new Vector3(Range(random, -FieldLayout.HalfSize - 6f, FieldLayout.HalfSize + 6f), 0f,
                    Range(random, -FieldLayout.HalfSize - 6f, FieldLayout.HalfSize + 6f));
                if (!Clear(p, 3f)) continue;
                var rotation = Quaternion.Euler(0f, Range(random, 0f, 360f), 0f);
                Mesh mesh = i % 3 == 0 ? ModelLibrary.Rock(i % 5) : i % 7 == 0 ? ModelLibrary.Skull() : ModelLibrary.DeadShrub(i % 4);
                graves.Append(mesh, Matrix4x4.TRS(p, rotation, Vector3.one * Range(random, 0.7f, 1.4f)));
            }

            // A broken iron fence along the field's edge.
            for (int side = 0; side < 4; side++)
            {
                var sideRotation = Quaternion.Euler(0f, side * 90f, 0f);
                for (float along = -FieldLayout.HalfSize; along < FieldLayout.HalfSize; along += 3f)
                {
                    if (random.NextDouble() < 0.35) continue;
                    Vector3 p = sideRotation * new Vector3(along, 0f, FieldLayout.HalfSize + 0.8f);
                    var lean = Quaternion.Euler(Range(random, -6f, 6f), 0f, Range(random, -4f, 4f));
                    graves.Append(ModelLibrary.FenceSection(), Matrix4x4.TRS(p, sideRotation * lean, Vector3.one));
                }
            }

            // Mausoleums in the corners, at the treeline.
            for (int corner = 0; corner < 4; corner++)
            {
                float angle = corner * 90f + 45f;
                Vector3 p = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, FieldLayout.HalfSize * 1.32f);
                graves.Append(ModelLibrary.Crypt(), Matrix4x4.TRS(p, Quaternion.LookRotation(-p), Vector3.one));
            }

            VisualFactory.CreateMesh("Graveyard", graves.Build("Graveyard"), parent, null, Layers.Field);
        }

        private static void BuildLights(Transform parent)
        {
            var posts = new MeshBuilder();
            Vector3[] lanternPositions =
            {
                new Vector3(3f, 0f, 9.5f), new Vector3(-3f, 0f, -9.5f), new Vector3(9.5f, 0f, -3f), new Vector3(-9.5f, 0f, 3f)
            };
            foreach (var p in lanternPositions)
            {
                var rotation = Quaternion.LookRotation(-p);
                posts.Append(ModelLibrary.LanternPost(), Matrix4x4.TRS(p, rotation, Vector3.one));
                AddLight(parent, p + rotation * new Vector3(0f, 2.3f, 0.45f), Palette.Candle, 7f, 2.2f);
            }
            VisualFactory.CreateMesh("Lantern Posts", posts.Build("Lantern Posts"), parent, null, Layers.Field);

            AddLight(parent, new Vector3(0f, 3f, 4.2f), Palette.Candle, 9f, 2.5f);
            AddLight(parent, new Vector3(0f, 7f, 0f), new Color(1f, 0.45f, 0.3f), 14f, 1.6f);
        }

        private static void AddLight(Transform parent, Vector3 position, Color color, float range, float intensity)
        {
            var go = new GameObject("Lantern Light") { layer = Layers.Field };
            go.transform.SetParent(parent, false);
            go.transform.position = position;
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

    /// <summary>Makes a light gutter like a candle.</summary>
    public sealed class LightFlicker : MonoBehaviour
    {
        private Light target;
        private float baseIntensity;
        private float seed;

        private void Awake()
        {
            target = GetComponent<Light>();
            baseIntensity = target.intensity;
            seed = Random.value * 100f;
        }

        private void Update()
        {
            float flicker = Mathf.PerlinNoise(seed, Time.time * 3.5f);
            target.intensity = baseIntensity * (0.75f + flicker * 0.4f);
        }
    }
}
