using System.Collections.Generic;
using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Visuals
{
    /// <summary>
    /// Creates renderable GameObjects and tinted material variants from the shared visual assets.
    /// </summary>
    public static class VisualFactory
    {
        private static readonly Dictionary<(Material, Color), Material> TintCache = new Dictionary<(Material, Color), Material>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static VisualAssets editorAssets;

        /// <summary>The shared visual assets: from the running game, or those supplied by an editor tool.</summary>
        public static VisualAssets Assets => editorAssets != null ? editorAssets : Game.Database.visuals;

        /// <summary>Lets editor tools build visuals without a running game.</summary>
        public static void UseAssets(VisualAssets assets) => editorAssets = assets;

        public static GameObject CreateMesh(string name, Mesh mesh, Transform parent, Material material = null,
            int layer = 0)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material != null ? material : Assets.lit;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        public static GameObject CreateEmpty(string name, Transform parent, int layer = 0)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>Returns a shared copy of <paramref name="source"/> with a different base colour.</summary>
        public static Material Tinted(Material source, Color color)
        {
            if (TintCache.TryGetValue((source, color), out var material) && material != null)
                return material;
            material = new Material(source) { name = $"{source.name} ({ColorUtility.ToHtmlStringRGBA(color)})" };
            material.SetColor(BaseColorId, color);
            TintCache[(source, color)] = material;
            return material;
        }

        private static readonly System.Collections.Generic.Dictionary<Material, Material> OnTopCache =
            new System.Collections.Generic.Dictionary<Material, Material>();

        /// <summary>
        /// A copy of an unlit material that draws over everything, menus included (used for the tracked hands,
        /// so a fingertip stays visible as it presses into a button). <paramref name="order"/> sorts such
        /// materials among themselves.
        /// </summary>
        public static Material OnTop(Material source, int order = 0)
        {
            if (OnTopCache.TryGetValue(source, out var material) && material != null) return material;
            material = new Material(source) { name = source.name + " (on top)" };
            material.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Overlay + order;
            OnTopCache[source] = material;
            return material;
        }

        public static Material Additive(Color color) => Tinted(Assets.unlitAdditive, color);
        public static Material Transparent(Color color) => Tinted(Assets.unlitTransparent, color);
        public static Material Opaque(Color color) => Tinted(Assets.unlitOpaque, color);
    }
}
