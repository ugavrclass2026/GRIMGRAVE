using System;
using System.IO;
using System.Linq;
using Grimgrave.Core;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Grimgrave.EditorTools
{
    /// <summary>
    /// One-click project setup: layers, generated textures and materials, definition assets, both scenes,
    /// and Quest-ready player, XR and rendering settings. Safe to run repeatedly; existing definition assets
    /// keep their tuned values.
    /// </summary>
    public static class ProjectSetup
    {
        private const string Root = "Assets/Grimgrave";
        private const string DataFolder = Root + "/Data";
        private const string MaterialFolder = Root + "/Materials";
        private const string TextureFolder = Root + "/Textures";
        private const string SceneFolder = Root + "/Scenes";
        private const string TmpEssentialsFont = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        [MenuItem("Grimgrave/Set Up Project", priority = 0)]
        public static void Run()
        {
            if (!ImportTextMeshProEssentials())
            {
                Debug.Log("[Grimgrave] Importing TextMesh Pro essentials. Run Grimgrave > Set Up Project again once the import finishes.");
                return;
            }

            ConfigureLayers();
            var visuals = CreateVisualAssets();
            CreateDatabase(visuals);
            AssetDatabase.SaveAssets();
            CreateScenes();
            QuestSettings.Apply();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Grimgrave] Project set up.");
        }

        // ---- TextMesh Pro -----------------------------------------------------------------------

        /// <returns>True when the essentials are already present.</returns>
        public static bool ImportTextMeshProEssentials()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpEssentialsFont) != null) return true;
            string package = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(package, false);
            return false;
        }

        // ---- Layers -----------------------------------------------------------------------------

        private static void ConfigureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 0; i < Layers.Indices.Length; i++)
                layers.GetArrayElementAtIndex(Layers.Indices[i]).stringValue = Layers.Names[i];
            tagManager.ApplyModifiedProperties();
        }

        // ---- Textures and materials -------------------------------------------------------------

        private static VisualAssets CreateVisualAssets()
        {
            EnsureFolder(MaterialFolder);
            EnsureFolder(TextureFolder);
            EnsureFolder(DataFolder);

            var noise = SaveTexture("Noise", TextureGenerator.TileableNoise(256), false, TextureWrapMode.Repeat);
            var soft = SaveTexture("SoftCircle", TextureGenerator.SoftCircle(64), true, TextureWrapMode.Clamp);
            var smoke = SaveTexture("Smoke", TextureGenerator.SmokePuff(128), true, TextureWrapMode.Clamp);

            var lit = Shader.Find("Grimgrave/Lit");
            var unlit = Shader.Find("Grimgrave/Unlit");
            var sky = Shader.Find("Grimgrave/Sky");

            var visuals = LoadOrCreate<VisualAssets>($"{DataFolder}/VisualAssets.asset");
            visuals.noise = noise;
            visuals.softCircle = soft;
            visuals.smoke = smoke;

            visuals.lit = SaveMaterial("Lit", lit, m =>
            {
                m.SetTexture("_DetailMap", noise);
                m.SetFloat("_DetailScale", 1.5f);
                m.SetFloat("_DetailStrength", 0.35f);
            });
            visuals.litPlain = SaveMaterial("LitPlain", lit, m =>
            {
                m.SetTexture("_DetailMap", noise);
                m.SetFloat("_DetailStrength", 0.06f);
            });
            visuals.ground = SaveMaterial("Ground", lit, m =>
            {
                m.SetTexture("_DetailMap", noise);
                m.SetFloat("_DetailScale", 0.3f);
                m.SetFloat("_DetailStrength", 0.5f);
                m.SetColor("_RimColor", Color.black);
            });

            visuals.unlitOpaque = SaveMaterial("UnlitOpaque", unlit, m => Blend(m, BlendMode.One, BlendMode.Zero, true, 2000, 0f));
            visuals.unlitTransparent = SaveMaterial("UnlitTransparent", unlit, m => Blend(m, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, 3000, 0f));
            visuals.unlitAdditive = SaveMaterial("UnlitAdditive", unlit, m => Blend(m, BlendMode.SrcAlpha, BlendMode.One, false, 3000, 2f));
            visuals.particleAdditive = SaveMaterial("ParticleAdditive", unlit, m =>
            {
                Blend(m, BlendMode.SrcAlpha, BlendMode.One, false, 3100, 2f);
                m.SetTexture("_BaseMap", soft);
                m.SetFloat("_Cull", (float)CullMode.Off);
            });
            visuals.particleAlpha = SaveMaterial("ParticleAlpha", unlit, m =>
            {
                Blend(m, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, 3050, 1f);
                m.SetTexture("_BaseMap", smoke);
                m.SetFloat("_Cull", (float)CullMode.Off);
            });
            visuals.sky = SaveMaterial("Sky", sky, m => { });

            visuals.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpEssentialsFont);
            EditorUtility.SetDirty(visuals);
            return visuals;
        }

        private static void Blend(Material material, BlendMode source, BlendMode destination, bool zWrite, int queue, float fogMode)
        {
            material.SetFloat("_SrcBlend", (float)source);
            material.SetFloat("_DstBlend", (float)destination);
            material.SetFloat("_ZWrite", zWrite ? 1f : 0f);
            material.SetFloat("_FogMode", fogMode);
            material.renderQueue = queue;
        }

        private static Material SaveMaterial(string name, Shader shader, Action<Material> configure)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.enableInstancing = true;
            configure(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D SaveTexture(string name, Texture2D texture, bool alpha, TextureWrapMode wrap)
        {
            string path = $"{TextureFolder}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = alpha;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = alpha;
            importer.wrapMode = wrap;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---- Definitions ------------------------------------------------------------------------

        private static GameDatabase CreateDatabase(VisualAssets visuals)
        {
            var database = LoadOrCreate<GameDatabase>($"{DataFolder}/GameDatabase.asset");
            database.visuals = visuals;
            database.balance = LoadOrCreate<BalanceSettings>($"{DataFolder}/Balance.asset");

            database.enemies = Enum.GetValues(typeof(EnemyType)).Cast<EnemyType>()
                .Select(type => Definition<EnemyDefinition>($"{DataFolder}/Enemies/{type}.asset", d => d.type = type, ContentDefaults.Apply))
                .ToList();
            database.towers = Enum.GetValues(typeof(TowerType)).Cast<TowerType>()
                .Select(type => Definition<TowerDefinition>($"{DataFolder}/Towers/{type}.asset", d => d.type = type, ContentDefaults.Apply))
                .ToList();
            database.weapons = Enum.GetValues(typeof(WeaponType)).Cast<WeaponType>()
                .Select(type => Definition<WeaponDefinition>($"{DataFolder}/Weapons/{type}.asset", d => d.type = type, ContentDefaults.Apply))
                .ToList();

            EditorUtility.SetDirty(database);
            return database;
        }

        private static T Definition<T>(string path, Action<T> identify, Action<T> defaults) where T : ScriptableObject
        {
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            identify(asset);
            defaults(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // ---- Scenes -----------------------------------------------------------------------------

        private static void CreateScenes()
        {
            EnsureFolder(SceneFolder);
            string menu = CreateScene(GameSession.MenuScene, typeof(MenuBootstrap));
            string game = CreateScene(GameSession.GameScene, typeof(GameBootstrap));
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(menu, true), new EditorBuildSettingsScene(game, true) };
            EditorSceneManager.OpenScene(menu);
        }

        private static string CreateScene(string name, Type bootstrap)
        {
            string path = $"{SceneFolder}/{name}.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Loaded after the new scene: opening a scene can unload in-memory references to assets.
            var database = AssetDatabase.LoadAssetAtPath<GameDatabase>($"{DataFolder}/GameDatabase.asset");
            var go = new GameObject("Bootstrap");
            var component = go.AddComponent(bootstrap);
            var serialized = new SerializedObject(component);
            serialized.FindProperty("database").objectReferenceValue = database;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        // ---- Helpers ----------------------------------------------------------------------------

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
