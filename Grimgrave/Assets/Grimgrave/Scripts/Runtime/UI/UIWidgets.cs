using System;
using Grimgrave.Core;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>
    /// Builders for the world-space interface: panels, labels, buttons, sliders and toggles. Panels face away
    /// from their viewer along +Z, matching Unity's convention for world-space UI.
    /// </summary>
    public static class UIFactory
    {
        public const float Depth = 0.012f;

        public static GameObject Panel(Transform parent, string name, Vector2 size, int layer = Layers.UI)
        {
            var root = VisualFactory.CreateEmpty(name, parent, layer);
            var frame = VisualFactory.CreateMesh("Frame", ModelLibrary.UnitCube(), root.transform, VisualFactory.Opaque(Palette.UIPanelEdge), layer);
            frame.transform.localScale = new Vector3(size.x + 0.024f, size.y + 0.024f, Depth);
            frame.transform.localPosition = new Vector3(0, 0, Depth * 0.6f);
            var back = VisualFactory.CreateMesh("Background", ModelLibrary.UnitCube(), root.transform, VisualFactory.Opaque(Palette.UIPanel), layer);
            back.transform.localScale = new Vector3(size.x, size.y, Depth);
            return root;
        }

        public static TextMeshPro Text(Transform parent, string text, float height, Color color, Vector3 localPosition,
            float width = 1f, TextAlignmentOptions alignment = TextAlignmentOptions.Center, int layer = Layers.UI)
        {
            var go = VisualFactory.CreateEmpty("Text", parent, layer);
            go.transform.localPosition = localPosition + new Vector3(0, 0, -Depth * 0.6f);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = VisualFactory.Assets.font;
            tmp.text = text;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.fontSize = height * TextScale;
            tmp.rectTransform.sizeDelta = new Vector2(width, height * 1.6f);
            return tmp;
        }

        /// <summary>TextMeshPro point size that yields one metre of cap height in 3D text.</summary>
        public const float TextScale = 13.5f;

        public static UIButton Button(Transform parent, string label, Vector2 size, Vector3 localPosition, Action onClick,
            int layer = Layers.UI)
        {
            var go = VisualFactory.CreateEmpty(label, parent, layer);
            go.transform.localPosition = localPosition;
            var button = go.AddComponent<UIButton>();
            button.Build(label, size, onClick, layer);
            return button;
        }

        public static UISlider Slider(Transform parent, string label, float width, Vector3 localPosition, float value,
            Action<float> onChanged, Func<float, string> format, int layer = Layers.UI)
        {
            var go = VisualFactory.CreateEmpty(label, parent, layer);
            go.transform.localPosition = localPosition;
            var slider = go.AddComponent<UISlider>();
            slider.Build(label, width, value, onChanged, format, layer);
            return slider;
        }
    }

    /// <summary>Shared hover behaviour for interactive widgets.</summary>
    public abstract class UIWidget : MonoBehaviour, IPointerTarget
    {
        protected bool Hovered { get; private set; }
        public bool Interactable { get; private set; } = true;

        public virtual void OnPointerEnter(UIPointer pointer)
        {
            Hovered = true;
            Refresh();
        }

        public virtual void OnPointerExit(UIPointer pointer)
        {
            Hovered = false;
            Refresh();
        }

        public virtual void OnPointerDown(UIPointer pointer, Vector3 point) { }
        public virtual void OnPointerDrag(UIPointer pointer, Vector3 point) { }
        public virtual void OnPointerUp(UIPointer pointer) { }

        public void SetInteractable(bool interactable)
        {
            Interactable = interactable;
            Refresh();
        }

        protected abstract void Refresh();
    }

    public sealed class UIButton : UIWidget
    {
        private MeshRenderer background;
        private TextMeshPro text;
        private Action onClick;
        private bool pressedInside;

        public TextMeshPro Label => text;

        public void Build(string label, Vector2 size, Action click, int layer)
        {
            onClick = click;
            var back = VisualFactory.CreateMesh("Background", ModelLibrary.UnitCube(), transform, VisualFactory.Opaque(Palette.UIButton), layer);
            back.transform.localScale = new Vector3(size.x, size.y, UIFactory.Depth);
            back.transform.localPosition = new Vector3(0, 0, -UIFactory.Depth);
            background = back.GetComponent<MeshRenderer>();
            text = UIFactory.Text(transform, label, Mathf.Min(size.y * 0.42f, 0.05f), Palette.UIText,
                new Vector3(0, 0, -UIFactory.Depth * 1.2f), size.x * 0.92f, TextAlignmentOptions.Center, layer);
            var collider = gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(size.x, size.y, UIFactory.Depth * 3f);
            collider.center = new Vector3(0, 0, -UIFactory.Depth);
            Refresh();
        }

        public void SetLabel(string label) => text.text = label;

        public override void OnPointerDown(UIPointer pointer, Vector3 point) => pressedInside = Interactable;

        public override void OnPointerUp(UIPointer pointer)
        {
            if (pressedInside && Hovered && Interactable)
            {
                UIPointer.PlayClick();
                pointer.Hand.Haptic(0.3f, 0.04f);
                onClick?.Invoke();
            }
            pressedInside = false;
        }

        protected override void Refresh()
        {
            if (background == null) return;
            Color color = !Interactable ? Palette.UIButtonDisabled : Hovered ? Palette.UIButtonHover : Palette.UIButton;
            background.sharedMaterial = VisualFactory.Opaque(color);
            text.color = Interactable ? Palette.UIText : Palette.UITextDim;
            transform.localScale = Hovered && Interactable ? new Vector3(1.03f, 1.03f, 1f) : Vector3.one;
        }
    }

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
            float x = transform.InverseTransformPoint(point).x;
            float previous = value;
            SetValue((x + width * 0.5f) / width);
            if (Mathf.Abs(previous - value) > 0.04f) pointer.Hand.Haptic(0.05f, 0.01f);
        }

        protected override void Refresh()
        {
            if (handle != null) handle.localScale = new Vector3(Hovered ? 0.026f : 0.02f, TrackHeight * 2.2f, UIFactory.Depth * 1.5f);
        }
    }
}
