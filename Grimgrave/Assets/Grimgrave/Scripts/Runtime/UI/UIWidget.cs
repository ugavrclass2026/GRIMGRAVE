using UnityEngine;

namespace Grimgrave.UI
{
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
        /// <summary>A fingertip pressed into the widget (hand tracking).</summary>
        public virtual void OnPoke(Vector3 point) { }
        /// <summary>The fingertip is still pushed in after a poke (each frame until it is pulled back out).</summary>
        public virtual void OnPokeHeld(Vector3 point) { }
        /// <summary>The fingertip was pulled back out after a poke.</summary>
        public virtual void OnPokeReleased() { }

        public void SetInteractable(bool interactable)
        {
            Interactable = interactable;
            Refresh();
        }

        protected abstract void Refresh();
    }
}
