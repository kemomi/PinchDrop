using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine;

namespace PinchDrop.Editor
{
    /// <summary>
    /// Command-line / CI entry point:
    ///
    ///   Unity -batchmode -projectPath . -executeMethod PinchDrop.Editor.HeadlessBuilder.BuildQuestApk -quit
    ///
    /// It prepares the Main scene, adds it to Build Settings, configures the Android player and the
    /// OpenXR loader/features through reflection (the Editor assembly does not reference the XR
    /// Management or OpenXR editor assemblies), then builds Builds/Quest/PinchDropQuest.apk.
    /// Required Quest/OpenXR configuration is fail-fast; optional interaction profiles log warnings.
    /// </summary>
    public static class HeadlessBuilder
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string OutputPath = "Builds/Quest/PinchDropQuest.apk";

        // These feature IDs are serialized into the Android OpenXR settings asset. Merely assigning
        // the OpenXR loader is not enough: a Quest build without Meta Quest Support can package
        // successfully but fail before the first XR frame is submitted on the headset.
        private static readonly string[] RequiredOpenXrFeatureIds =
        {
            "com.unity.openxr.feature.metaquest",
            "com.unity.openxr.feature.input.handtrackingsubsystem"
        };

        private static readonly string[] InteractionOpenXrFeatureIds =
        {
            "com.unity.openxr.feature.input.handinteraction",
            "com.unity.openxr.feature.input.palmpose",
            "com.unity.openxr.feature.input.oculustouch",
            "com.unity.openxr.feature.input.metaquestplus",
            "com.unity.openxr.feature.input.metaquestpro"
        };

        // This app reads XRHandSubsystem joints directly. Meta Hand Tracking Aim is not needed and
        // XR Hands 1.10.0 can dereference uncreated MetaAimHand input devices every frame on Quest
        // when this feature is enabled with the legacy input backend.
        private static readonly string[] DisabledOpenXrFeatureIds =
        {
            "com.unity.openxr.feature.input.metahandtrackingaim",
            // The app uses environment passthrough, not protected camera-frame access. Enabling the
            // AR camera feature would unnecessarily require API 32 and the Meta Session feature.
            "com.unity.openxr.feature.arfoundation-meta-camera"
        };

        [MenuItem("PinchDrop/Prepare Project (scene + player)")]
        public static void PrepareProject()
        {
            ConfigurePlayer();
            ConfigureIcons();
            EnsureMainScene();
            ConfigureXrLoader();
            AssetDatabase.SaveAssets();
            Debug.Log("[PinchDrop] Project preparation finished.");
        }

        [MenuItem("PinchDrop/Headless Build Quest APK")]
        public static void BuildQuestApk()
        {
            try
            {
                PrepareProject();
                SwitchToAndroid();

                string directory = Path.GetDirectoryName(OutputPath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = OutputPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                Debug.Log($"[PinchDrop] Build result={summary.result} errors={summary.totalErrors} " +
                          $"warnings={summary.totalWarnings} size={summary.totalSize} output={summary.outputPath}");

                if (summary.result != BuildResult.Succeeded)
                {
                    Debug.LogError("[PinchDrop] APK build failed.");
                    EditorApplication.Exit(1);
                    return;
                }

                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[PinchDrop] Build threw: {exception}");
                EditorApplication.Exit(2);
            }
        }

        private static void SwitchToAndroid()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
                return;

            bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Android, BuildTarget.Android);
            if (!switched)
                Debug.LogError("[PinchDrop] Could not switch the active build target to Android. " +
                               "Install Android Build Support, SDK/NDK and OpenJDK in Unity Hub.");
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "PinchDrop";
            PlayerSettings.productName = "PinchDrop Quest";
            PlayerSettings.applicationIdentifier = "com.pinchdrop.quest";
            PlayerSettings.bundleVersion = "0.2.0";
            PlayerSettings.Android.bundleVersionCode = 3;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.ForceInternal;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.gpuSkinning = true;

            // Quest apps are immersive; keep the splash short and skip the Unity logo requirement.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.forceSDCardPermission = false;

            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Android, ApiCompatibilityLevel.NET_Standard);

            // Quest is a fully immersive VR app: no flat 2D splash window, VR intent filter enabled.
            PlayerSettings.Android.androidIsGame = true;
            PlayerSettings.Android.androidTVCompatibility = false;
            PlayerSettings.Android.minifyRelease = false;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.SetPropertyBool("androidVr", true, BuildTargetGroup.Android);
            PlayerSettings.SetPropertyBool("androidVrHandTracking", true, BuildTargetGroup.Android);
            PlayerSettings.SetPropertyBool("androidVrEyeTracking", true, BuildTargetGroup.Android);
        }

        private static void ConfigureIcons()
        {
            const string iconPath = "Assets/Artwork/app-icon.png";
            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            if (icon == null)
            {
                Debug.LogWarning($"[PinchDrop] Launcher icon {iconPath} not found; " +
                                 "run Tools/import_launcher_icon.py then reimport.");
                return;
            }

            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, new[] { icon }, IconKind.Application);
            Debug.Log("[PinchDrop] Android launcher icon assigned from " + iconPath);
        }

        private static void EnsureMainScene()
        {
            if (!File.Exists(ScenePath))
            {
                Debug.Log("[PinchDrop] Main scene missing; creating it with MainSceneBuilder.");
                MainSceneBuilder.CreateMainScene();
            }

            if (!File.Exists(ScenePath))
            {
                Debug.LogError("[PinchDrop] Main scene could not be created.");
                return;
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            EditorSceneManager.OpenScene(ScenePath);
        }

        private static void ConfigureXrLoader()
        {
            try
            {
                XRGeneralSettingsPerBuildTarget perTarget = EnsureXrSettingsAsset();
                if (perTarget == null)
                {
                    Debug.LogWarning("[PinchDrop] Could not create XR General Settings asset.");
                    return;
                }

                if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android))
                    perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
                if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
                    perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);

                XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
                if (manager == null)
                {
                    Debug.LogWarning("[PinchDrop] No XR manager settings for Android.");
                    return;
                }

                bool assigned = XRPackageMetadataStore.AssignLoader(
                    manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Android);
                Debug.Log($"[PinchDrop] OpenXR loader assigned: {assigned}");
                EditorUtility.SetDirty(manager);
                AssetDatabase.SaveAssets();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[PinchDrop] OpenXR loader assignment failed: {exception}");
            }

            ConfigureOpenXrSettings();
        }

        /// <summary>Finds the XR General Settings asset, creating it (with per-target entries) if absent.</summary>
        private static XRGeneralSettingsPerBuildTarget EnsureXrSettingsAsset()
        {
            MethodInfo tryFind = typeof(XRGeneralSettingsPerBuildTarget).GetMethod(
                "TryFindSettingsAsset", BindingFlags.NonPublic | BindingFlags.Static);
            if (tryFind != null)
            {
                object[] arguments = { null };
                if ((bool)tryFind.Invoke(null, arguments) && arguments[0] is XRGeneralSettingsPerBuildTarget found)
                    return found;
            }

            var perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            const string directory = "Assets/XR";
            if (!AssetDatabase.IsValidFolder(directory))
                AssetDatabase.CreateFolder("Assets", "XR");
            string path = $"{directory}/XRGeneralSettingsPerBuildTarget.asset";
            AssetDatabase.CreateAsset(perTarget, path);

            foreach (BuildTargetGroup group in new[]
                     {
                         BuildTargetGroup.Android, BuildTargetGroup.Standalone
                     })
            {
                perTarget.CreateDefaultSettingsForBuildTarget(group);
                perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            }

            AssetDatabase.SaveAssets();
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
            Debug.Log($"[PinchDrop] Created XR settings asset at {path}.");
            return perTarget;
        }

        private static void ConfigureOpenXrSettings()
        {
            try
            {
                // Populate OpenXRSettings.features with every feature discovered in the installed
                // packages before looking anything up. New settings assets start with features: [],
                // which made the previous enable loop a silent no-op.
                UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);

                OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                if (settings == null)
                {
                    throw new BuildFailedException("[PinchDrop] OpenXR Android settings unavailable.");
                }

                foreach (string featureId in RequiredOpenXrFeatureIds)
                    EnableOpenXrFeature(featureId, required: true);

                foreach (string featureId in InteractionOpenXrFeatureIds)
                    EnableOpenXrFeature(featureId, required: false);

                foreach (string featureId in DisabledOpenXrFeatureIds)
                    DisableOpenXrFeature(featureId);

                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();

                foreach (string featureId in RequiredOpenXrFeatureIds)
                {
                    OpenXRFeature feature = UnityEditor.XR.OpenXR.Features.FeatureHelpers
                        .GetFeatureWithIdForBuildTarget(BuildTargetGroup.Android, featureId);
                    if (feature == null || !feature.enabled)
                        throw new BuildFailedException(
                            $"[PinchDrop] Required OpenXR feature is not enabled: {featureId}");
                }
            }
            catch (Exception exception)
            {
                if (exception is BuildFailedException)
                    throw;
                throw new BuildFailedException(
                    $"[PinchDrop] OpenXR settings configuration failed: {exception}");
            }
        }

        private static void EnableOpenXrFeature(string featureId, bool required)
        {
            OpenXRFeature feature = UnityEditor.XR.OpenXR.Features.FeatureHelpers
                .GetFeatureWithIdForBuildTarget(BuildTargetGroup.Android, featureId);
            if (feature == null)
            {
                string message = $"[PinchDrop] OpenXR feature is not installed: {featureId}";
                if (required)
                    throw new BuildFailedException(message);
                Debug.LogWarning(message);
                return;
            }

            feature.enabled = true;
            EditorUtility.SetDirty(feature);
            Debug.Log($"[PinchDrop] Enabled OpenXR feature {feature.GetType().FullName} ({featureId}).");
        }

        private static void DisableOpenXrFeature(string featureId)
        {
            OpenXRFeature feature = UnityEditor.XR.OpenXR.Features.FeatureHelpers
                .GetFeatureWithIdForBuildTarget(BuildTargetGroup.Android, featureId);
            if (feature == null)
                return;

            feature.enabled = false;
            EditorUtility.SetDirty(feature);
            Debug.Log($"[PinchDrop] Disabled unused OpenXR feature {feature.GetType().FullName} ({featureId}).");
        }

    }
}
