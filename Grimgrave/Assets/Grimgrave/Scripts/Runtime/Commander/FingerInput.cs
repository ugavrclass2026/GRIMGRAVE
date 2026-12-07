using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.UI;
using Grimgrave.Visuals;
using Grimgrave.World;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// Physical pieces are played with bare hands: the index fingertip presses menu buttons, and holding it on
    /// the real table (the map lines up with it) away from any piece places a ping there.
    ///
    /// Both are deliberate gestures so a hand moving past a menu or resting near the board does nothing:
    /// a button only presses when the fingertip comes at it from the front and pushes in past its face, and
    /// needs the finger pulled back out before it can press again. A ping needs the fingertip held on one spot
    /// of the map for a moment, with a ring filling up to show it is coming.
    /// </summary>
    public sealed class FingerInput : MonoBehaviour
    {
        // ---- Buttons ----
        /// <summary>How far around the fingertip to look for widgets (metres).</summary>
        private const float SearchRadius = 0.03f;
        /// <summary>The fingertip must be at least this far in front of a button's face to get ready to press it.</summary>
        private const float ArmDistance = 0.01f;
        /// <summary>Within this distance in front of a button, it highlights.</summary>
        private const float HoverDistance = 0.045f;
        /// <summary>Pushing this far past the face presses.</summary>
        private const float PressDepth = 0.005f;
        /// <summary>Forgiveness around a button's edges.</summary>
        private const float EdgeMargin = 0.006f;
        /// <summary>Minimum time between two presses by one finger.</summary>
        private const float RearmTime = 0.3f;

        // ---- Pings ----
        /// <summary>A fingertip this close to the map (metres) is touching the table.</summary>
        private const float TouchHeight = 0.02f;
        /// <summary>The finger must lift this high before touching again can start another ping.</summary>
        private const float LiftHeight = 0.04f;
        /// <summary>How long the fingertip stays on one spot to ping it.</summary>
        private const float PingHoldTime = 0.45f;
        /// <summary>Drifting further than this (metres) while holding starts the hold again from the new spot.</summary>
        private const float PingHoldRadius = 0.015f;
        /// <summary>Taps this close to a real piece (board cm) are the hand handling the piece, not a ping.</summary>
        private const float PieceClearance = 3.5f;

        /// <summary>Light smoothing of the tracked fingertip (1/s), to take the shimmer out of hand tracking.</summary>
        private const float TipSmoothing = 30f;

        private sealed class Finger
        {
            public HandRig Hand;
            public GameObject Dot;
            public bool WasTracked;
            public Vector3 Tip;
            public bool HadTip;

            public UIWidget Hovered;
            public UIWidget Armed;
            /// <summary>Pushed in and not yet pulled back out (sliders follow the finger meanwhile).</summary>
            public UIWidget Pressing;
            public float RearmAt;

            public bool Lifted = true;
            public bool Pinging;
            public float PingStart;
            public Vector3 PingPoint;
            public Transform PingRing;
        }

        private MapView map;
        private PhysicalBoard board;
        private Finger[] fingers;
        private readonly Collider[] hits = new Collider[12];

        public static FingerInput Create(XRRig rig, MapView map, PhysicalBoard board)
        {
            var input = rig.gameObject.AddComponent<FingerInput>();
            input.map = map;
            input.board = board;
            input.fingers = new[] { input.NewFinger(rig.Left), input.NewFinger(rig.Right) };
            return input;
        }

        private Finger NewFinger(HandRig hand)
        {
            var dot = VisualFactory.CreateMesh("Fingertip", ModelLibrary.UnitSphere(), hand.Fingertip,
                VisualFactory.OnTop(VisualFactory.Additive(Palette.Holy), 2), Layers.UI); // drawn with the menus, over them
            dot.transform.localScale = Vector3.one * 0.012f;
            dot.SetActive(false);
            var ring = VisualFactory.CreateMesh("Ping Hold", ModelLibrary.UnitRing(), map.Content, VisualFactory.Additive(Palette.Spectral), Layers.Commander);
            ring.SetActive(false);
            return new Finger { Hand = hand, Dot = dot, PingRing = ring.transform };
        }

        /// <summary>True while either hand is tracked without its controller.</summary>
        public bool AnyHandTracked => fingers[0].WasTracked || fingers[1].WasTracked;

        private void Update()
        {
            foreach (var finger in fingers) UpdateFinger(finger);
        }

        private void UpdateFinger(Finger finger)
        {
            bool tracked = finger.Hand.IsHandTracked;
            if (tracked != finger.WasTracked)
            {
                finger.WasTracked = tracked;
                finger.Hand.SetModelVisible(!tracked); // the gauntlet follows the controller, not a bare hand
                finger.Dot.SetActive(tracked);
                finger.HadTip = false;
            }
            if (!tracked)
            {
                ReleaseWidgets(finger);
                CancelPing(finger);
                return;
            }

            Vector3 raw = finger.Hand.Fingertip.position;
            finger.Tip = finger.HadTip ? Vector3.Lerp(finger.Tip, raw, 1f - Mathf.Exp(-TipSmoothing * Time.unscaledDeltaTime)) : raw;
            finger.HadTip = true;

            if (UpdateButtons(finger))
            {
                CancelPing(finger);
                return;
            }
            UpdateTableTap(finger, finger.Tip);
        }

        // ---- Buttons ----------------------------------------------------------------------------

        /// <returns>True while the fingertip is busy with a widget (so it isn't also touching the map).</returns>
        private bool UpdateButtons(Finger finger)
        {
            Vector3 tip = finger.Tip;

            // A press in progress lasts until the finger is pulled back out in front of the face.
            if (finger.Pressing != null)
            {
                var pressing = finger.Pressing;
                if (pressing == null || !pressing.isActiveAndEnabled || !Measure(pressing, tip, EdgeMargin * 4f, out float depth) || depth > ArmDistance * 0.5f)
                {
                    if (pressing != null) pressing.OnPokeReleased();
                    finger.Pressing = null;
                }
                else
                {
                    pressing.OnPokeHeld(tip);
                    SetHovered(finger, pressing);
                    return true;
                }
            }

            UIWidget widget = null;
            float front = 0f;
            float best = float.MaxValue;
            int count = Physics.OverlapSphereNonAlloc(tip, SearchRadius, hits, 1 << Layers.UI, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var candidate = hits[i].GetComponentInParent<UIWidget>();
                if (candidate == null || !candidate.isActiveAndEnabled) continue;
                if (!Measure(candidate, tip, EdgeMargin, out float distance)) continue;
                if (Mathf.Abs(distance) >= best) continue;
                best = Mathf.Abs(distance);
                widget = candidate;
                front = distance;
            }

            bool near = widget != null && front < HoverDistance && front > -0.03f;
            SetHovered(finger, near ? widget : null);
            if (widget == null)
            {
                finger.Armed = null;
                return false;
            }

            // Ready when the finger is out in front of this button; pressed when it then pushes in past the face.
            if (finger.Armed != widget) finger.Armed = front > ArmDistance ? widget : null;
            if (finger.Armed == widget && front < -PressDepth && Time.unscaledTime >= finger.RearmAt)
            {
                finger.Armed = null;
                finger.Pressing = widget;
                finger.RearmAt = Time.unscaledTime + RearmTime;
                widget.OnPoke(tip);
            }
            return near;
        }

        /// <summary>
        /// Where the fingertip is relative to a widget's face: <paramref name="front"/> is its distance in front of
        /// the face (negative once pushed in). False if the fingertip is off to the side of the widget.
        /// </summary>
        private static bool Measure(UIWidget widget, Vector3 tip, float margin, out float front)
        {
            front = 0f;
            var box = widget.GetComponent<BoxCollider>();
            if (box == null) return false;
            Vector3 local = widget.transform.InverseTransformPoint(tip);
            Vector3 c = box.center, half = box.size * 0.5f;
            // Widgets face their viewer along -Z; the visible face sits one UI depth inside the collider's front.
            float face = c.z - half.z + UIFactory.Depth;
            front = (face - local.z) * widget.transform.lossyScale.z;
            return Mathf.Abs(local.x - c.x) <= half.x + margin && Mathf.Abs(local.y - c.y) <= half.y + margin;
        }

        private static void SetHovered(Finger finger, UIWidget widget)
        {
            if (finger.Hovered == widget) return;
            if (finger.Hovered != null) finger.Hovered.OnPointerExit(null);
            finger.Hovered = widget;
            if (widget != null) widget.OnPointerEnter(null);
        }

        private static void ReleaseWidgets(Finger finger)
        {
            if (finger.Pressing != null) finger.Pressing.OnPokeReleased();
            finger.Pressing = null;
            finger.Armed = null;
            SetHovered(finger, null);
        }

        // ---- Pings ------------------------------------------------------------------------------

        private void UpdateTableTap(Finger finger, Vector3 tip)
        {
            float height = Vector3.Dot(tip - map.Content.position, map.Up);
            if (height > LiftHeight) finger.Lifted = true;
            if (!board.Active || !finger.Lifted || height > TouchHeight || !Game.IsRunning)
            {
                CancelPing(finger);
                return;
            }

            Vector3 field = map.WorldToField(tip);
            if (Mathf.Abs(field.x) > FieldLayout.HalfSize || Mathf.Abs(field.z) > FieldLayout.HalfSize || NearPiece(field))
            {
                CancelPing(finger);
                return;
            }

            if (!finger.Pinging || Vector3.Distance(tip, finger.PingPoint) > PingHoldRadius)
            {
                finger.Pinging = true;
                finger.PingStart = Time.unscaledTime;
                finger.PingPoint = tip;
            }

            float progress = (Time.unscaledTime - finger.PingStart) / PingHoldTime;
            finger.PingRing.gameObject.SetActive(true);
            finger.PingRing.localPosition = map.WorldToField(finger.PingPoint) + Vector3.up * 0.2f;
            finger.PingRing.localScale = Vector3.one * Mathf.Lerp(3.5f, 1.2f, Mathf.Clamp01(progress));
            if (progress < 1f) return;

            CancelPing(finger);
            finger.Lifted = false;
            Game.Pings.Place(map.WorldToField(finger.PingPoint));
            SoundPlayer.PlayGlobal(SoundId.Ping, 0.5f);
        }

        private bool NearPiece(Vector3 field)
        {
            foreach (var piece in board.Detections)
                if (Vector2.Distance(new Vector2(piece.x, piece.z), new Vector2(field.x, field.z)) < PieceClearance) return true;
            return false;
        }

        private static void CancelPing(Finger finger)
        {
            finger.Pinging = false;
            if (finger.PingRing.gameObject.activeSelf) finger.PingRing.gameObject.SetActive(false);
        }
    }
}
