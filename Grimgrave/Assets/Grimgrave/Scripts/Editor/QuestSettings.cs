using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.OpenXR;

namespace Grimgrave.EditorTools
{
    /// <summary>
    /// Player, OpenXR and URP settings for Meta Quest 2 and 3: Android ARM64 with IL2CPP and Vulkan, single-pass
    /// rendering, both Touch controller profiles, 4x MSAA and no HDR, shadows or post-processing.
    /// </summary>
    public static class QuestSettings
    {
        private const string PipelineAssetPath = "Assets/Settings/Mobile_RPAsset.asset";

        /// <summary>
        /// Quest support, the Quest 2 (Touch) and Quest 3 (Touch Plus) controller profiles, and bare hands:
        /// XR Hands' joint tracking draws the hands and drives fingertip presses with physical pieces.
        /// </summary>
        private static readonly string[] RequiredFeatures =
            { "MetaQuestFeature", "OculusTouchControllerProfile", "MetaQuestTouchPlusControllerProfile", "HandInteractionProfile", "HandTracking" };

        public static void Apply()
        {
            ConfigurePlayer();
            ConfigureOpenXR();
            ConfigureRendering();
        }

        private static void ConfigurePlayer()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "Team Scarlet";
            PlayerSettings.productName = "Grimgrave";
            PlayerSettings.SetApplicationIdentifier(android, "com.teamscarlet.grimgrave");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        }

        /// <summary>Makes sure every OpenXR feature the game needs is on; run before each build.</summary>
        public static void EnableRequiredFeatures() => ConfigureOpenXR();

        private static void ConfigureOpenXR()
        {
            var generalSettings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            if (generalSettings != null && generalSettings.Manager != null)
                generalSettings.InitManagerOnStart = true;

            // Picks up features from packages added since the settings were made (XR Hands' hand tracking).
            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings == null) return;
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            var found = new System.Collections.Generic.HashSet<string>();
            foreach (var feature in settings.GetFeatures())
            {
                if (RequiredFeatures.Contains(feature.GetType().Name))
                {
                    feature.enabled = true;
                    found.Add(feature.GetType().Name);
                    EditorUtility.SetDirty(feature);
                }
            }
            foreach (var name in RequiredFeatures.Where(n => !found.Contains(n)))
                Debug.LogWarning($"[Grimgrave] OpenXR feature {name} not found for Android; is its package installed?");
            EditorUtility.SetDirty(settings);
        }

        private static void ConfigureRendering()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (pipeline == null)
            {
                Debug.LogWarning($"[Grimgrave] {PipelineAssetPath} not found; rendering settings left unchanged.");
                return;
            }

            pipeline.msaaSampleCount = 4;
            pipeline.supportsHDR = false;
            pipeline.renderScale = 1f;
            pipeline.shadowDistance = 0f;
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_MainLightShadowsSupported").boolValue = false;
            serialized.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            serialized.FindProperty("m_AdditionalLightsRenderingMode").intValue = 1;
            serialized.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 4;
            serialized.FindProperty("m_RequireDepthTexture").boolValue = false;
            serialized.FindProperty("m_RequireOpaqueTexture").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            int mobile = System.Array.IndexOf(QualitySettings.names, "Mobile");
            if (mobile >= 0) QualitySettings.SetQualityLevel(mobile, true);
        }
    }
}
