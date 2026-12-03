using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.Trailer
{
    /// <summary>
    /// Puppets the player's VR rig for first-person shots: scripted head and hand poses and controller buttons,
    /// fed in before the game reads them each frame.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class PovDriver : MonoBehaviour
    {
        public XRRig Rig { get; private set; }

        public Vector3 HeadPosition;
        public Quaternion HeadRotation = Quaternion.identity;
        public Vector3 LeftPosition;
        public Quaternion LeftRotation = Quaternion.identity;
        public Vector3 RightPosition;
        public Quaternion RightRotation = Quaternion.identity;
        /// <summary>When set, the hand's pointer aims at this point instead of along the hand.</summary>
        [System.NonSerialized] public Vector3? LeftAimAt;
        [System.NonSerialized] public Vector3? RightAimAt;

        public float LeftTrigger, LeftGrip, RightTrigger, RightGrip;
        public bool RightPrimary;

        public static PovDriver Attach(XRRig rig)
        {
            var simulator = rig.GetComponent<DesktopSimulator>();
            if (simulator != null) DestroyImmediate(simulator);
            rig.enabled = false;
            var driver = rig.gameObject.AddComponent<PovDriver>();
            driver.Rig = rig;
            driver.HeadPosition = rig.Head.position;
            driver.HeadRotation = rig.Head.rotation;
            driver.LeftPosition = rig.Left.Grip.position;
            driver.RightPosition = rig.Right.Grip.position;
            return driver;
        }

        /// <summary>Places a hand relative to the head, in head space (x right, y up, z forward).</summary>
        public Vector3 FromHead(Vector3 offset) => HeadPosition + HeadRotation * offset;

        private void Update()
        {
            Rig.Head.SetPositionAndRotation(HeadPosition, HeadRotation);
            Place(Rig.Left, LeftPosition, LeftRotation, LeftAimAt);
            Place(Rig.Right, RightPosition, RightRotation, RightAimAt);
            Rig.Left.Input.Set(LeftTrigger, LeftGrip, Vector2.zero, false, false, false);
            Rig.Right.Input.Set(RightTrigger, RightGrip, Vector2.zero, RightPrimary, false, false);
        }

        private static void Place(HandRig hand, Vector3 position, Quaternion rotation, Vector3? aimAt)
        {
            hand.Grip.SetPositionAndRotation(position, rotation);
            var aimRotation = aimAt.HasValue && (aimAt.Value - position).sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(aimAt.Value - position, Vector3.up)
                : rotation;
            hand.Aim.SetPositionAndRotation(position, aimRotation);
        }
    }
}
