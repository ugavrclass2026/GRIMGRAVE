using Grimgrave.Visuals;
using UnityEngine;
using UnityEngine.XR;

namespace Grimgrave.XR
{
    /// <summary>
    /// A tracked controller: its grip pose (this transform), aim pose, buttons, a smoothed velocity for throws
    /// and swings, haptics, and the gauntlet the player sees.
    /// </summary>
    public sealed class HandRig : MonoBehaviour
    {
        private const int VelocitySamples = 6;

        private readonly Vector3[] localPositions = new Vector3[VelocitySamples];
        private readonly float[] sampleTimes = new float[VelocitySamples];
        private int sampleIndex;
        private int sampleCount;

        public Hand Hand { get; private set; }
        public HandInput Input { get; } = new HandInput();
        public Transform Grip => transform;
        public Transform Aim { get; private set; }
        /// <summary>The index fingertip, valid while <see cref="IsHandTracked"/> (controllers put down).</summary>
        public Transform Fingertip { get; set; }
        /// <summary>The bare hand is tracked (the player put the controller down).</summary>
        public bool IsHandTracked { get; set; }
        public GameObject Model { get; private set; }
        /// <summary>World-space velocity, unaffected by teleporting or snap turning.</summary>
        public Vector3 Velocity { get; private set; }

        private Transform origin;

        public void Initialize(Hand hand, Transform aim, Transform rigOrigin, int layer)
        {
            Hand = hand;
            Aim = aim;
            origin = rigOrigin;
            Model = VisualFactory.CreateMesh("Gauntlet", ModelLibrary.Gauntlet(hand == Hand.Left), transform, null, layer);
        }

        public void SetModelVisible(bool visible)
        {
            if (Model != null) Model.SetActive(visible);
        }

        private void LateUpdate()
        {
            Vector3 local = origin.InverseTransformPoint(transform.position);
            localPositions[sampleIndex] = local;
            sampleTimes[sampleIndex] = Time.unscaledTime;
            sampleIndex = (sampleIndex + 1) % VelocitySamples;
            sampleCount = Mathf.Min(sampleCount + 1, VelocitySamples);

            if (sampleCount < 2)
            {
                Velocity = Vector3.zero;
                return;
            }
            int oldest = (sampleIndex - sampleCount + VelocitySamples) % VelocitySamples;
            int newest = (sampleIndex - 1 + VelocitySamples) % VelocitySamples;
            float elapsed = sampleTimes[newest] - sampleTimes[oldest];
            Vector3 localVelocity = elapsed > 0.0001f ? (localPositions[newest] - localPositions[oldest]) / elapsed : Vector3.zero;
            Velocity = origin.TransformDirection(localVelocity);
        }

        public void Haptic(float amplitude, float duration)
        {
            var device = InputDevices.GetDeviceAtXRNode(Hand == Hand.Left ? XRNode.LeftHand : XRNode.RightHand);
            if (device.isValid) device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
        }
    }
}
