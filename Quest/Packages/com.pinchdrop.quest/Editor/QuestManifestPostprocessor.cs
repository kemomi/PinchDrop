using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace PinchDrop.Editor
{
    /// <summary>
    /// Post-processes the generated Gradle project so the Quest build is actually launchable:
    ///
    ///  * adds MAIN/LAUNCHER plus the com.oculus.intent.category.VR category to the player activity,
    ///  * marks the app as focus-aware for Quest,
    ///  * keeps the INTERNET permission the runtime's streaming assets need.
    ///
    /// Unity 6's GameActivity entry has no intent filter by default, and a headset will only list the
    /// app if the VR category is present.
    /// </summary>
    public class QuestManifestPostprocessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        private const string ActivityName = "com.pinchdrop.quest.PinchDropGameActivity";
        private const string UnityGameActivityName = "com.unity3d.player.UnityPlayerGameActivity";
        private const string LegacyActivityName = "com.unity3d.player.UnityPlayerActivity";

        private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                UnityEngine.Debug.LogWarning($"[PinchDrop] AndroidManifest not found at {manifestPath}");
                return;
            }

            XDocument document = XDocument.Load(manifestPath);
            XElement manifest = document.Root;
            XElement application = manifest?.Element("application");
            if (application == null)
                return;

            XElement activity = application.Elements("activity")
                .FirstOrDefault(a => (string)a.Attribute(Android + "name") == ActivityName)
                ?? application.Elements("activity")
                    .FirstOrDefault(a => (string)a.Attribute(Android + "name") == UnityGameActivityName)
                ?? application.Elements("activity")
                    .FirstOrDefault(a => (string)a.Attribute(Android + "name") == LegacyActivityName)
                ?? application.Elements("activity").FirstOrDefault();

            if (activity == null)
            {
                activity = new XElement("activity", new XAttribute(Android + "name", ActivityName));
                application.Add(activity);
            }

            activity.SetAttributeValue(Android + "name", ActivityName);
            activity.SetAttributeValue(Android + "exported", "true");
            activity.SetAttributeValue(Android + "launchMode", "singleTask");
            activity.SetAttributeValue(Android + "screenOrientation", "landscape");
            // Keep the Unity player alive as Horizon moves between 2D and immersive displays.
            activity.SetAttributeValue(Android + "configChanges",
                "orientation|screenSize|smallestScreenSize|screenLayout|density|uiMode|keyboard|keyboardHidden|navigation|touchscreen|colorMode");
            // UnityPlayerGameActivity derives from Android GameActivity/AppCompatActivity. The
            // legacy UnityThemeSelector is based on android:Theme.Holo and crashes in
            // AppCompatDelegate before Unity can initialize on Quest. Match Unity 6's own
            // GameActivity manifest template instead.
            bool usesGameActivity = (string)activity.Attribute(Android + "name") != LegacyActivityName;
            activity.SetAttributeValue(
                Android + "theme",
                usesGameActivity
                    ? "@style/BaseUnityGameActivityTheme"
                    : "@style/UnityThemeSelector");

            XElement filter = activity.Elements("intent-filter")
                .FirstOrDefault(element => element.Elements("action")
                    .Any(action => (string)action.Attribute(Android + "name") == "android.intent.action.MAIN"))
                ?? activity.Elements("intent-filter").FirstOrDefault();
            if (filter == null)
            {
                filter = new XElement("intent-filter");
                activity.Add(filter);
            }

            EnsureNamedElement(filter, "action", "android.intent.action.MAIN");
            EnsureNamedElement(filter, "category", "android.intent.category.LAUNCHER");
            EnsureNamedElement(filter, "category", "com.oculus.intent.category.VR");

            if (activity.Elements("meta-data")
                .All(m => (string)m.Attribute(Android + "name") != "com.oculus.vr.focusaware"))
            {
                activity.Add(new XElement("meta-data",
                    new XAttribute(Android + "name", "com.oculus.vr.focusaware"),
                    new XAttribute(Android + "value", "true")));
            }

            // Meta Quest Support and XR Hands normally inject these entries. Keep them here as a
            // final packaging invariant as well, so a missing/changed package build hook cannot
            // produce another APK that installs but immediately exits before its first XR frame.
            XElement headTracking = EnsureNamedElement(
                manifest, "uses-feature", "android.hardware.vr.headtracking");
            headTracking.SetAttributeValue(Android + "required", "true");
            headTracking.SetAttributeValue(Android + "version", "1");

            EnsureNamedElement(manifest, "uses-permission", "com.oculus.permission.HAND_TRACKING");
            EnsureNamedElement(manifest, "uses-permission", "horizonos.permission.HAND_TRACKING");
            XElement handTracking = EnsureNamedElement(
                manifest, "uses-feature", "oculus.software.handtracking");
            handTracking.SetAttributeValue(Android + "required", "false");

            XElement passthrough = EnsureNamedElement(
                manifest, "uses-feature", "com.oculus.feature.PASSTHROUGH");
            passthrough.SetAttributeValue(Android + "required", "true");

            XElement supportedDevices = EnsureNamedElement(
                application, "meta-data", "com.oculus.supportedDevices");
            supportedDevices.SetAttributeValue(
                Android + "value", "quest|quest2|cambria|eureka|quest3s");

            document.Save(manifestPath);
            UnityEngine.Debug.Log(
                $"[PinchDrop] Patched {manifestPath} with Quest launch, headset and hand-tracking metadata.");
        }

        private static XElement EnsureNamedElement(
            XElement parent, string elementName, string androidName)
        {
            XElement element = parent.Elements(elementName)
                .FirstOrDefault(candidate =>
                    (string)candidate.Attribute(Android + "name") == androidName);
            if (element != null)
                return element;

            element = new XElement(
                elementName, new XAttribute(Android + "name", androidName));
            parent.Add(element);
            return element;
        }
    }
}
