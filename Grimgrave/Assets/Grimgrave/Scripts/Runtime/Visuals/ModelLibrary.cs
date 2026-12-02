using System;
using System.Collections.Generic;
using UnityEngine;

namespace Grimgrave.Visuals
{
    /// <summary>
    /// Procedurally modelled meshes for every object in the game. Meshes are built on first use and cached,
    /// so the field and the commander's miniature map share the same geometry.
    /// </summary>
    public static partial class ModelLibrary
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        private static Mesh Cached(string key, Action<MeshBuilder> build)
        {
            if (Cache.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var builder = new MeshBuilder();
            build(builder);
            mesh = builder.Build(key);
            Cache[key] = mesh;
            return mesh;
        }

        /// <summary>Deterministic pseudo-random numbers so procedural variation is stable between runs.</summary>
        private sealed class Rng
        {
            private System.Random random;
            public Rng(int seed) => random = new System.Random(seed);
            public float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
            public int Range(int min, int maxExclusive) => random.Next(min, maxExclusive);
            public bool Chance(float probability) => random.NextDouble() < probability;
            public Color Vary(Color color, float amount)
            {
                float v = Range(1f - amount, 1f + amount);
                return new Color(color.r * v, color.g * v, color.b * v, color.a);
            }
        }

        private static Quaternion Yaw(float degrees) => Quaternion.Euler(0f, degrees, 0f);

        /// <summary>A stone octagonal plinth shared by most towers.</summary>
        private static void Plinth(MeshBuilder b, float radius = 1.5f, float height = 0.45f)
        {
            b.Cylinder(Vector3.zero, radius, radius * 0.92f, height, 8, Palette.StoneDark, angleOffset: 22.5f);
            b.Cylinder(new Vector3(0, height, 0), radius * 0.92f, radius * 0.86f, 0.08f, 8, Palette.Stone, angleOffset: 22.5f);
        }

        /// <summary>A small pennant on a pole, used to mark upgrades.</summary>
        private static void Pennant(MeshBuilder b, Vector3 baseCenter, float height, Color cloth, float glow = 0f)
        {
            b.Beam(baseCenter, baseCenter + Vector3.up * height, 0.04f, 0.03f, 4, Palette.Iron);
            Vector3 top = baseCenter + Vector3.up * height;
            b.Quad(top + new Vector3(0, -0.05f, 0), top + new Vector3(0, -0.55f, 0), top + new Vector3(0.7f, -0.35f, 0.05f),
                top + new Vector3(0.75f, -0.1f, 0.05f), Vector3.forward, cloth, glow);
            b.Quad(top + new Vector3(0, -0.05f, 0), top + new Vector3(0, -0.55f, 0), top + new Vector3(0.7f, -0.35f, 0.05f),
                top + new Vector3(0.75f, -0.1f, 0.05f), Vector3.back, cloth, glow);
        }

        /// <summary>A simple lit lantern hanging or standing at a point.</summary>
        private static void Lantern(MeshBuilder b, Vector3 bottom, float size = 0.25f)
        {
            b.Box(bottom + Vector3.up * size * 0.5f, new Vector3(size, size, size), Palette.Candle, 1.2f);
            b.Box(bottom + Vector3.up * (size + 0.03f), new Vector3(size * 1.3f, 0.06f, size * 1.3f), Palette.Iron);
            b.Cone(bottom + Vector3.up * (size + 0.06f), size * 0.7f, size * 0.5f, 4, Palette.Iron, angleOffset: 45f);
            b.Box(bottom - Vector3.up * 0.03f, new Vector3(size * 1.2f, 0.06f, size * 1.2f), Palette.Iron);
        }
    }
}
