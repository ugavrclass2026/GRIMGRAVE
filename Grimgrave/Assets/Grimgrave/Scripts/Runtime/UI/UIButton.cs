using System;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.UI
{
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
            UIFactory.FitInto(text, new Vector2(size.x * 0.9f, size.y * 0.88f));
            var collider = gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(size.x, size.y, UIFactory.Depth * 3f);
            collider.center = new Vector3(0, 0, -UIFactory.Depth);
            Refresh();
        }

        public void SetLabel(string label) => text.text = label;

        /// <summary>The label's largest size (cap height in metres); it still shrinks to fit the button.</summary>
        public void SetLabelHeight(float height) => text.fontSizeMax = height * UIFactory.TextScale;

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

        public override void OnPoke(Vector3 point)
        {
            if (!Interactable) return;
            UIPointer.PlayClick();
            onClick?.Invoke();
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
}
