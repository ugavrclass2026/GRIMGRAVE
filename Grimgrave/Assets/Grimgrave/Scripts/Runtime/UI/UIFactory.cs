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

        /// <summary>
        /// Keeps text inside a box: it starts at its set size and shrinks (down to <paramref name="minHeight"/>)
        /// until it fits, so long names and descriptions never spill over their neighbours.
        /// </summary>
        public static TextMeshPro FitInto(TextMeshPro text, Vector2 box, float minHeight = 0.009f)
        {
            text.rectTransform.sizeDelta = box;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = Mathf.Min(minHeight * TextScale, text.fontSize);
            text.enableAutoSizing = true;
            return text;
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
}
