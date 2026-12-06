using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Grimgrave.EditorTools
{
    /// <summary>Builds the Quest APK from the scenes in the build list.</summary>
    public static class BuildTools
    {
        public const string OutputPath = "Builds/Grimgrave.apk";

        [MenuItem("Grimgrave/Build Quest APK", priority = 20)]
        public static void BuildApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            // Online play uses raw sockets, which "Auto" doesn't always detect, so ask for the permission outright.
            PlayerSettings.Android.forceInternetPermission = true;
            // Bare-hand input (physical pieces) needs the hand interaction profile; older checkouts have it off.
            QuestSettings.EnableRequiredFeatures();
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath) ?? "Builds");
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
                Debug.Log($"[Grimgrave] Built {OutputPath} ({summary.totalSize / (1024f * 1024f):0.0} MB) in {summary.totalTime.TotalSeconds:0}s.");
            else
                Debug.LogError($"[Grimgrave] Build {summary.result} with {summary.totalErrors} errors.");
        }
    }
}
