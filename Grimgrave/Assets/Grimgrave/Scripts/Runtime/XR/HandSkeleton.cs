using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace Grimgrave.XR
{
    /// <summary>
    /// Shows the player's real hands when they put the controllers down: Quest hand tracking (XR Hands) gives
    /// 26 joints per hand, drawn as pale knuckles joined by bones. It also keeps each <see cref="HandRig"/>'s
    /// <see cref="HandRig.Fingertip"/> on the index fingertip and its <see cref="HandRig.IsHandTracked"/> flag
    /// current, which is what finger presses use.
    /// </summary>
    public sealed class HandSkeleton : MonoBehaviour
    {
        private const float KnuckleSize = 0.016f;
        private const float TipSize = 0.013f;
        private const float BoneWidth = 0.010f;

        /// <summary>Each finger from the wrist out, plus a line across the knuckles so the palm reads as one shape.</summary>
        private static readonly XRHandJointID[][] Chains =
        {
            new[] { XRHandJointID.Wrist, XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip },
            new[] { XRHandJointID.Wrist, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip },
            new[] { XRHandJointID.Wrist, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip },
            new[] { XRHandJointID.Wrist, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip },
            new[] { XRHandJointID.Wrist, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip },
            new[] { XRHandJointID.IndexProximal, XRHandJointID.MiddleProximal, XRHandJointID.RingProximal, XRHandJointID.LittleProximal },
        };

        private sealed class Visual
        {
            public HandRig Rig;
            public Handedness Side;
            public GameObject Root;
            public readonly Dictionary<XRHandJointID, Transform> Joints = new Dictionary<XRHandJointID, Transform>();
            public readonly List<(XRHandJointID from, XRHandJointID to, Transform rod)> Bones = new List<(XRHandJointID, XRHandJointID, Transform)>();
        }

        private readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
        private readonly Dictionary<XRHandJointID, Vector3> positions = new Dictionary<XRHandJointID, Vector3>();
        private XRHandSubsystem subsystem;
        private Visual[] hands;

        public static HandSkeleton Create(XRRig rig)
        {
            var skeleton = rig.gameObject.AddComponent<HandSkeleton>();
            skeleton.hands = new[] { skeleton.Build(rig.Left, Handedness.Left), skeleton.Build(rig.Right, Handedness.Right) };
            return skeleton;
        }

        private Visual Build(HandRig rig, Handedness side)
        {
            var visual = new Visual { Rig = rig, Side = side };
            // Menus are drawn by the rig's menu overlay camera, after the world. The hands go on the same layer,
            // drawn after the menus and over everything, so the fingertip stays visible while pressing a button.
            // (They have no colliders, so pointers and finger presses never hit them.)
            visual.Root = VisualFactory.CreateEmpty($"{side} Hand Skeleton", transform, Layers.UI);
            var bone = VisualFactory.OnTop(VisualFactory.Opaque(Palette.Bone * 0.9f), 0);
            var knuckle = VisualFactory.OnTop(VisualFactory.Opaque(Palette.Bone), 1);
            foreach (var chain in Chains)
            {
                for (int i = 0; i < chain.Length; i++)
                {
                    var id = chain[i];
                    if (!visual.Joints.ContainsKey(id))
                    {
                        bool tip = id == XRHandJointID.ThumbTip || id == XRHandJointID.IndexTip || id == XRHandJointID.MiddleTip ||
                                   id == XRHandJointID.RingTip || id == XRHandJointID.LittleTip;
                        var joint = VisualFactory.CreateMesh(id.ToString(), ModelLibrary.UnitSphere(), visual.Root.transform, knuckle, Layers.UI);
                        joint.transform.localScale = Vector3.one * (tip ? TipSize : KnuckleSize);
                        visual.Joints[id] = joint.transform;
                    }
                    if (i == 0) continue;
                    var rod = VisualFactory.CreateMesh($"{chain[i - 1]}-{id}", ModelLibrary.UnitRod(), visual.Root.transform, bone, Layers.UI);
                    visual.Bones.Add((chain[i - 1], id, rod.transform));
                }
            }
            visual.Root.SetActive(false);
            return visual;
        }

        private void OnEnable() => Application.onBeforeRender += Refresh;
        private void OnDisable() => Application.onBeforeRender -= Refresh;

        private void Update() => Refresh();

        private void Refresh()
        {
            if (hands == null) return;
            if (subsystem == null || !subsystem.running)
            {
                subsystem = null;
                SubsystemManager.GetSubsystems(subsystems);
                foreach (var candidate in subsystems)
                    if (candidate.running) { subsystem = candidate; break; }
            }
            foreach (var visual in hands)
            {
                XRHand hand = default;
                bool tracked = subsystem != null &&
                               (hand = visual.Side == Handedness.Left ? subsystem.leftHand : subsystem.rightHand).isTracked;
                visual.Rig.IsHandTracked = tracked;
                if (visual.Root.activeSelf != tracked) visual.Root.SetActive(tracked);
                if (tracked) Pose(visual, hand);
            }
        }

        private void Pose(Visual visual, XRHand hand)
        {
            // Joint poses are in tracking space, which is this rig's local space (like the controllers).
            positions.Clear();
            foreach (var pair in visual.Joints)
            {
                if (!hand.GetJoint(pair.Key).TryGetPose(out var pose)) continue;
                positions[pair.Key] = pose.position;
                pair.Value.localPosition = pose.position;
                if (pair.Key == XRHandJointID.IndexTip && visual.Rig.Fingertip != null)
                    visual.Rig.Fingertip.SetLocalPositionAndRotation(pose.position, pose.rotation);
            }
            foreach (var (from, to, rod) in visual.Bones)
            {
                if (!positions.TryGetValue(from, out var a) || !positions.TryGetValue(to, out var b))
                {
                    rod.gameObject.SetActive(false);
                    continue;
                }
                Vector3 along = b - a;
                float length = along.magnitude;
                rod.gameObject.SetActive(length > 0.001f);
                if (length <= 0.001f) continue;
                rod.localPosition = a;
                rod.localRotation = Quaternion.FromToRotation(Vector3.up, along / length);
                rod.localScale = new Vector3(BoneWidth, length, BoneWidth);
            }
        }
    }
}
