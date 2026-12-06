using Grimgrave.Core;
using Grimgrave.UI;
using Grimgrave.Visuals;
using Grimgrave.World;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// Physical pieces are played with bare hands: the index fingertip presses menu buttons, and touching the
    /// real table (the map lines up with it) away from any piece places a ping there.
    /// </summary>
    public sealed class FingerInput : MonoBehaviour
    {
        private const float PokeRadius = 0.009f;
        /// <summary>After pressing a button, the next press needs a short pause (no double taps).</summary>
        private const float RearmTime = 0.35f;
        /// <summary>A fingertip this close to the map (metres) is touching the table.</summary>
        private const float TouchHeight = 0.018f;
        /// <summary>The finger must lift this high before touching again counts as a new tap.</summary>
        private const float LiftHeight = 0.04f;
        /// <summary>Taps this close to a real piece (board cm) are the hand handling the piece, not a ping.</summary>
        private const float PieceClearance = 3.5f;

        private sealed class Finger
        {
            public HandRig Hand;
            public Vector3 LastTip;
            public bool HadTip;
            public UIWidget Hovered;
            public float RearmAt;
            public bool Lifted = true;
            public GameObject Dot;
            public bool WasTracked;
        }

        private MapView map;
        private PhysicalBoard board;
        private Finger[] fingers;
        private readonly Collider[] hits = new Collider[8];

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
            var dot = VisualFactory.CreateMesh("Fingertip", ModelLibrary.UnitSphere(), hand.Fingertip, VisualFactory.Additive(Palette.Holy), Layers.Commander);
            dot.transform.localScale = Vector3.one * 0.012f;
            dot.SetActive(false);
            return new Finger { Hand = hand, Dot = dot };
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
                SetHovered(finger, null);
                return;
            }

            Vector3 tip = finger.Hand.Fingertip.position;
            Vector3 from = finger.HadTip ? finger.LastTip : tip;
            finger.LastTip = tip;
            finger.HadTip = true;

            // Buttons: sweep from last frame's tip so a quick jab can't pass through a thin button unseen.
            int count = Physics.OverlapCapsuleNonAlloc(from, tip, PokeRadius, hits, 1 << Layers.UI, QueryTriggerInteraction.Collide);
            UIWidget widget = null;
            for (int i = 0; i < count && widget == null; i++)
                widget = hits[i].GetComponentInParent<UIWidget>();
            if (widget != finger.Hovered)
            {
                SetHovered(finger, widget);
                if (widget != null && Time.unscaledTime >= finger.RearmAt)
                {
                    finger.RearmAt = Time.unscaledTime + RearmTime;
                    widget.OnPoke();
                }
            }
            if (widget != null) return;

            UpdateTableTap(finger, tip);
        }

        private void SetHovered(Finger finger, UIWidget widget)
        {
            if (finger.Hovered == widget) return;
            if (finger.Hovered != null) finger.Hovered.OnPointerExit(null);
            finger.Hovered = widget;
            if (widget != null) widget.OnPointerEnter(null);
        }

        private void UpdateTableTap(Finger finger, Vector3 tip)
        {
            float height = Vector3.Dot(tip - map.Content.position, map.Up);
            if (height > LiftHeight) finger.Lifted = true;
            if (!board.Active || !finger.Lifted || height > TouchHeight || !Game.IsRunning) return;

            Vector3 field = map.WorldToField(tip);
            if (Mathf.Abs(field.x) > FieldLayout.HalfSize || Mathf.Abs(field.z) > FieldLayout.HalfSize) return;
            foreach (var piece in board.Detections)
                if (Vector2.Distance(new Vector2(piece.x, piece.z), new Vector2(field.x, field.z)) < PieceClearance) return;

            finger.Lifted = false;
            Game.Pings.Place(field);
        }
    }
}
