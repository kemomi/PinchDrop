using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PinchDrop.Editor
{
    /// <summary>
    /// Packaging entry point for Quest/Android builds. This runs inside the Unity Editor on the
    /// MacBook; the offline sandbox has no Unity Editor or Android toolchain, so it cannot execute
    /// this builder directly.
    /// </summary>
    public static class QuestApkBuilder
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string OutputPath = "Builds/Quest/PinchDropQuest.apk";

        [MenuItem("PinchDrop/Build Quest APK")]
        public static BuildReport BuildQuestApk()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            HeadlessBuilder.PrepareProject();

            string outputDirectory = Path.GetDirectoryName(OutputPath);
            if (!string.IsNullOrEmpty(outputDirectory))
                Directory.CreateDirectory(outputDirectory);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            return BuildPipeline.BuildPlayer(options);
        }
    }
}
