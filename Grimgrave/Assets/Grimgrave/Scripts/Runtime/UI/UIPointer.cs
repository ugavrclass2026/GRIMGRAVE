using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>Anything a controller laser can hover and press.</summary>
    public interface IPointerTarget
    {
        void OnPointerEnter(UIPointer pointer);
        void OnPointerExit(UIPointer pointer);
        void OnPointerDown(UIPointer pointer, Vector3 point);
        void OnPointerDrag(UIPointer pointer, Vector3 point);
        void OnPointerUp(UIPointer pointer);
    }

    /// <summary>
    /// A laser from a controller's aim pose. The trigger presses whatever it points at; the target keeps
    /// receiving drag updates until the trigger is released.
    /// </summary>
    public sealed class UIPointer : MonoBehaviour
    {
        private const float MaxDistance = 6f;
        private const float IdleLength = 0.25f;

        private HandRig hand;
        private LineRenderer line;
        private Transform cursor;
        private IPointerTarget hovered;
        private IPointerTarget pressed;
        private int mask;

        public HandRig Hand => hand;
        public bool HasHit { get; private set; }
        public RaycastHit Hit { get; private set; }
        public IPointerTarget Hovered => hovered;
        /// <summary>When false the pointer only appears while it touches something.</summary>
        public bool AlwaysVisible { get; set; }
        /// <summary>When true the trigger is left for other uses (e.g. weapons) and nothing is pressed.</summary>
        public bool Suspended { get; set; }

        public static UIPointer Attach(HandRig hand, int layerMask)
        {
            var pointer = hand.Aim.gameObject.AddComponent<UIPointer>();
            pointer.hand = hand;
            pointer.mask = layerMask;

            pointer.line = hand.Aim.gameObject.AddComponent<LineRenderer>();
            pointer.line.useWorldSpace = true;
            pointer.line.positionCount = 2;
            pointer.line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.004f), new Keyframe(1f, 0.0015f));
            pointer.line.sharedMaterial = VisualFactory.Additive(new Color(1f, 0.75f, 0.4f, 0.55f));
            pointer.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pointer.line.gameObject.layer = 0;

            var dot = VisualFactory.CreateMesh("Cursor", ModelLibrary.UnitSphere(), null, VisualFactory.Additive(Palette.UIAccent));
            dot.transform.localScale = Vector3.one * 0.012f;
            pointer.cursor = dot.transform;
            return pointer;
        }

        private void Update()
        {
            if (IsDestroyed(hovered)) hovered = null;
            if (IsDestroyed(pressed)) pressed = null;

            var aim = hand.Aim;
            RaycastHit hit = default;
            HasHit = !Suspended && Physics.Raycast(aim.position, aim.forward, out hit, MaxDistance, mask, QueryTriggerInteraction.Collide);
            Hit = hit;

            IPointerTarget target = HasHit ? hit.collider.GetComponentInParent<IPointerTarget>() : null;
            if (pressed == null && !ReferenceEquals(target, hovered))
            {
                hovered?.OnPointerExit(this);
                hovered = target;
                if (hovered != null)
                {
                    hovered.OnPointerEnter(this);
                    hand.Haptic(0.1f, 0.02f);
                }
            }

            var input = hand.Input;
            if (!Suspended)
            {
                if (input.TriggerDown && hovered != null)
                {
                    pressed = hovered;
                    pressed.OnPointerDown(this, hit.point);
                }
                else if (pressed != null && input.TriggerHeld)
                {
                    Vector3 point = HasHit ? hit.point : aim.position + aim.forward * 1f;
                    pressed.OnPointerDrag(this, point);
                }
                if (pressed != null && !input.TriggerHeld)
                {
                    pressed.OnPointerUp(this);
                    pressed = null;
                }
            }

            UpdateVisuals(aim, hit);
        }

        private void UpdateVisuals(Transform aim, RaycastHit hit)
        {
            bool visible = !Suspended && (HasHit || AlwaysVisible);
            line.enabled = visible;
            cursor.gameObject.SetActive(visible && HasHit);
            if (!visible) return;

            Vector3 end = HasHit ? hit.point : aim.position + aim.forward * IdleLength;
            line.SetPosition(0, aim.position);
            line.SetPosition(1, end);
            if (HasHit) cursor.position = hit.point;
        }

        private static bool IsDestroyed(IPointerTarget target) => target is Object unityObject && unityObject == null;

        /// <summary>Releases any hover or press, e.g. when the pointer is hidden.</summary>
        public void Clear()
        {
            if (!IsDestroyed(pressed)) pressed?.OnPointerUp(this);
            pressed = null;
            if (!IsDestroyed(hovered)) hovered?.OnPointerExit(this);
            hovered = null;
        }

        private void OnDisable()
        {
            Clear();
            if (line != null) line.enabled = false;
            if (cursor != null) cursor.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (cursor != null) Destroy(cursor.gameObject);
        }

        public static void PlayClick() => SoundPlayer.PlayGlobal(SoundId.UIClick, 0.6f);
    }
}
