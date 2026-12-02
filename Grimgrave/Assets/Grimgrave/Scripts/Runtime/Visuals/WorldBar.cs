using UnityEngine;

namespace Grimgrave.Visuals
{
    /// <summary>
    /// A small billboarded bar (health, progress) that faces the viewer.
    /// </summary>
    public sealed class WorldBar : MonoBehaviour
    {
        private Transform fill;
        private float width;

        public static WorldBar Create(Transform parent, Vector3 localPosition, float width, float height, Color color, int layer)
        {
            var root = VisualFactory.CreateEmpty("Bar", parent, layer);
            root.transform.localPosition = localPosition;
            var bar = root.AddComponent<WorldBar>();
            bar.width = width;

            var back = VisualFactory.CreateMesh("Back", ModelLibrary.UnitQuad(), root.transform,
                VisualFactory.Opaque(new Color(0.05f, 0.04f, 0.05f)), layer);
            back.transform.localScale = new Vector3(width + height * 0.4f, height * 1.4f, 1f);
            back.transform.localPosition = new Vector3(0, 0, 0.002f);

            var fillPivot = VisualFactory.CreateEmpty("FillPivot", root.transform, layer);
            fillPivot.transform.localPosition = new Vector3(-width * 0.5f, 0, 0);
            var fillQuad = VisualFactory.CreateMesh("Fill", ModelLibrary.UnitQuad(), fillPivot.transform, VisualFactory.Opaque(color), layer);
            fillQuad.transform.localPosition = new Vector3(0.5f, 0, 0);
            fillPivot.transform.localScale = new Vector3(width, height, 1f);
            bar.fill = fillPivot.transform;
            return bar;
        }

        public void SetFraction(float fraction)
        {
            var scale = fill.localScale;
            scale.x = Mathf.Max(0.0001f, width * Mathf.Clamp01(fraction));
            fill.localScale = scale;
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        private void LateUpdate()
        {
            var camera = Camera.main;
            if (camera == null) return;
            Vector3 toCamera = transform.position - camera.transform.position;
            if (toCamera.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(toCamera, Vector3.up);
        }
    }
}
