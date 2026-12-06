using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace Grimgrave.EditorTools
{
    /// <summary>
    /// Asks Quest for hand tracking in the APK's manifest. Without these entries the headset never hands the
    /// game bare-hand data, and the Commander can't press buttons with a fingertip when playing with
    /// physical pieces. Controllers keep working either way (the feature is not "required").
    /// </summary>
    public sealed class HandTrackingManifest : IPostGenerateGradleAndroidProject
    {
        private const string AndroidNs = "http://schemas.android.com/apk/res/android";

        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath)) return;

            var document = new XmlDocument();
            document.Load(manifestPath);
            XmlElement manifest = document.DocumentElement;
            if (manifest == null) return;

            bool changed = Add(document, manifest, "uses-permission", "com.oculus.permission.HAND_TRACKING", null);
            changed |= Add(document, manifest, "uses-feature", "oculus.software.handtracking", "false");
            if (changed) document.Save(manifestPath);
        }

        private static bool Add(XmlDocument document, XmlElement manifest, string tag, string name, string required)
        {
            foreach (XmlNode node in manifest.SelectNodes(tag))
                if (node is XmlElement existing && existing.GetAttribute("name", AndroidNs) == name) return false;

            var element = document.CreateElement(tag);
            SetAndroid(document, element, "name", name);
            if (required != null) SetAndroid(document, element, "required", required);
            manifest.AppendChild(element);
            return true;
        }

        private static void SetAndroid(XmlDocument document, XmlElement element, string attribute, string value)
        {
            var node = document.CreateAttribute("android", attribute, AndroidNs);
            node.Value = value;
            element.Attributes.Append(node);
        }
    }
}
