using System;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.UI
{
    public sealed class UISlider : UIWidget
    {
        private const float TrackHeight = 0.022f;

        private float width;
        private float value;
        private Transform fill;
        private Transform handle;
        private TextMeshPro label;
        private string labelText;
        private Action<float> onChanged;
        private Func<float, string> format;

        public float Value => value;

        public void Build(string title, float trackWidth, float initial, Action<float> changed, Func<float, string> formatter, int layer)
        {
            width = trackWidth;
            labelText = title;
            onChanged = changed;
            format = formatter;

            label = UIFactory.Text(transform, "", 0.032f, Palette.UIText, new Vector3(0, 0.045f, 0), width, TextAlignmentOptions.Left, layer);
            var track = VisualFactory.CreateMesh("Track", ModelLibrary.UnitCube(), transform, VisualFactory.Opaque(Palette.UIButton), layer);
            track.transform.localScale = new Vector3(width, TrackHeight, UIFactory.Depth);
            track.transform.localPosition = new Vector3(0, 0, -UIFactory.Depth);

            var fillPivot = VisualFactory.CreateEmpty("FillPivot", transform, layer);
            fillPivot.transform.localPosition = new Vector3(-width * 0.5f, 0, -UIFactory.Depth * 1.3f);
            var fillQuad = VisualFactory.CreateMesh("Fill", ModelLibrary.UnitCube(), fillPivot.transform, VisualFactory.Opaque(Palette.Crimson), layer);
            fillQuad.transform.localPosition = new Vector3(0.5f, 0, 0);
            fill = fillPivot.transform;

            var knob = VisualFactory.CreateMesh("Handle", ModelLibrary.UnitCube(), transform, VisualFactory.Opaque(Palette.UIAccent), layer);
            knob.transform.localScale = new Vector3(0.02f, TrackHeight * 2.2f, UIFactory.Depth * 1.5f);
            handle = knob.transform;

            var collider = gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(width + 0.04f, TrackHeight * 4f, UIFactory.Depth * 3f);
            collider.center = new Vector3(0, 0, -UIFactory.Depth);
            SetValue(initial, false);
        }

        public void SetValue(float newValue, bool notify = true)
        {
            value = Mathf.Clamp01(newValue);
            fill.localScale = new Vector3(Mathf.Max(0.0001f, width * value), TrackHeight * 0.8f, UIFactory.Depth);
            handle.localPosition = new Vector3(-width * 0.5f + width * value, 0, -UIFactory.Depth * 1.6f);
            label.text = $"{labelText}: {format(value)}";
            if (notify) onChanged?.Invoke(value);
        }

        public override void OnPointerDown(UIPointer pointer, Vector3 point) => OnPointerDrag(pointer, point);

        public override void OnPointerDrag(UIPointer pointer, Vector3 point)
        {
            float previous = value;
            SetFromPoint(point);
            if (pointer != null && Mathf.Abs(previous - value) > 0.04f) pointer.Hand.Haptic(0.05f, 0.01f);
        }

        // A fingertip pushed into the track sets the value, and drags it until the finger is pulled back out.
        public override void OnPoke(Vector3 point) => SetFromPoint(point);
        public override void OnPokeHeld(Vector3 point) => SetFromPoint(point);

        private void SetFromPoint(Vector3 point)
        {
            float x = transform.InverseTransformPoint(point).x;
            float next = Mathf.Clamp01((x + width * 0.5f) / width);
            if (!Mathf.Approximately(next, value)) SetValue(next);
        }

        protected override void Refresh()
        {
            if (handle != null) handle.localScale = new Vector3(Hovered ? 0.026f : 0.02f, TrackHeight * 2.2f, UIFactory.Depth * 1.5f);
        }
    }
}
