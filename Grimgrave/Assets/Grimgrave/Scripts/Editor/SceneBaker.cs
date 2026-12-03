using System;
using System.IO;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Grimgrave.EditorTools
{
    /// <summary>
    /// Generates the MainMenu and Game scenes from code and saves them so they can be edited by hand. Generated
    /// meshes, materials and textures become assets under Assets/Grimgrave/Generated, and scenery is marked
    /// static so builds batch it. Once baked, the scenes are the source of truth: only rebuild deliberately.
    /// </summary>
    public static class SceneBaker
    {
        public const string MenuScenePath = "Assets/Grimgrave/Scenes/MainMenu.unity";
        public const string GameScenePath = "Assets/Grimgrave/Scenes/Game.unity";
        private const string SceneFolder = "Assets/Grimgrave/Scenes";
        private const string GeneratedFolder = "Assets/Grimgrave/Generated";
        private const string DatabasePath = "Assets/Grimgrave/Data/GameDatabase.asset";

        public static bool ScenesExist => File.Exists(MenuScenePath) && File.Exists(GameScenePath);

        [MenuItem("Grimgrave/Rebuild Scenes (Discards Scene Edits)", priority = 10)]
        private static void RebuildWithConfirmation()
        {
            bool confirmed = EditorUtility.DisplayDialog("Rebuild Grimgrave scenes?",
                "This regenerates the MainMenu and Game scenes from code and throws away every change you have made to " +
                "them by hand. It cannot be undone.", "Rebuild scenes", "Cancel");
            if (!confirmed || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Bake();
        }

        /// <summary>Regenerates both scenes without asking. Prefer the menu item, which confirms first.</summary>
        public static void Bake()
        {
            var database = LoadDatabase();
            if (database == null)
            {
                Debug.LogError("[Grimgrave] Run Grimgrave > Set Up Project before baking scenes.");
                return;
            }

            VisualFactory.UseAssets(database.visuals);
            try
            {
                ResetFolder(GeneratedFolder);
                EnsureFolder(SceneFolder);

                BakeScene(MenuScenePath, () =>
                {
                    var scenery = SceneComposer.ComposeMenuScene();
                    var bootstrap = new GameObject("Bootstrap").AddComponent<MenuBootstrap>();
                    Wire(bootstrap, ("database", LoadDatabase()), ("scenery", scenery));
                    MarkStatic(scenery, null);
                });

                BakeScene(GameScenePath, () =>
                {
                    var layout = SceneComposer.ComposeGameScene();
                    var bootstrap = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
                    Wire(bootstrap, ("database", LoadDatabase()), ("layout", layout));
                    MarkStatic(layout.FieldScenery, null);
                    MarkStatic(layout.StrategyRoom, layout.WarTable.transform);
                });

                EnsureBuildSettings();
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(GameScenePath);
                Debug.Log("[Grimgrave] Scenes rebuilt. Edit them freely; gameplay markers live under Layout > Gameplay Markers.");
            }
            finally
            {
                VisualFactory.UseAssets(null);
            }
        }

        /// <summary>
        /// Loads the database fresh each time: opening a new scene can unload assets that are only referenced
        /// from script variables, leaving stale references that serialize as missing.
        /// </summary>
        private static GameDatabase LoadDatabase() => AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);

        public static void EnsureBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true)
            };
        }

        private static void BakeScene(string path, Action compose)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            compose();
            string folder = $"{GeneratedFolder}/{Path.GetFileNameWithoutExtension(path)}";
            EnsureFolder(folder);
            foreach (var root in scene.GetRootGameObjects())
                Persist(root, folder);
            EditorSceneManager.SaveScene(scene, path);
        }

        private static void Wire(Object target, params (string field, Object value)[] references)
        {
            var serialized = new SerializedObject(target);
            foreach (var (field, value) in references)
                serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- Persisting generated content -------------------------------------------------------

        /// <summary>Saves every in-memory mesh, material and texture under <paramref name="root"/> as an asset.</summary>
        private static void Persist(GameObject root, string folder)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                // TextMesh Pro rebuilds its own mesh at runtime.
                if (filter.GetComponent<TMP_Text>() != null) continue;
                var mesh = filter.sharedMesh;
                if (mesh != null && !EditorUtility.IsPersistent(mesh)) Save(mesh, $"{folder}/Meshes", ".asset");
            }

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.GetComponent<TMP_Text>() != null) continue;
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null || EditorUtility.IsPersistent(material)) continue;
                    foreach (string property in material.GetTexturePropertyNames())
                    {
                        var texture = material.GetTexture(property);
                        if (texture != null && !EditorUtility.IsPersistent(texture)) Save(texture, $"{folder}/Textures", ".asset");
                    }
                    Save(material, $"{folder}/Materials", ".mat");
                }
            }
        }

        private static void Save(Object asset, string folder, string extension)
        {
            EnsureFolder(folder);
            string name = string.Join("_", asset.name.Split(Path.GetInvalidFileNameChars()));
            if (string.IsNullOrWhiteSpace(name)) name = asset.GetType().Name;
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}{extension}");
            AssetDatabase.CreateAsset(asset, path);
        }

        /// <summary>Marks scenery for static batching, leaving out anything that moves at runtime.</summary>
        private static void MarkStatic(GameObject root, Transform exclude)
        {
            if (root == null) return;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (exclude != null && renderer.transform.IsChildOf(exclude)) continue;
                if (renderer.GetComponent<TMP_Text>() != null) continue;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
            }
        }

        // ---- Folders ----------------------------------------------------------------------------

        private static void ResetFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) AssetDatabase.DeleteAsset(path);
            EnsureFolder(path);
        }

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
