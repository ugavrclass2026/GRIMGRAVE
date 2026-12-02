using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.World;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.Trooper
{
    /// <summary>
    /// Mid-range arc teleport: hold the off-hand grip to aim, release to blink there. Recharges over three seconds.
    /// </summary>
    public sealed class TeleportController : MonoBehaviour
    {
        private const int ArcSegments = 30;
        private const float ArcTimeStep = 0.06f;
        private const float Gravity = 9.81f;

        private XRRig rig;
        private TrooperUnit trooper;
        private ScreenOverlay overlay;
        private LineRenderer arc;
        private Transform marker;
        private MeshRenderer markerRenderer;
        private bool aiming;
        private bool valid;
        private Vector3 target;
        private readonly Vector3[] points = new Vector3[ArcSegments];

        public HandRig Hand { get; set; }

        public void Initialize(XRRig owner, TrooperUnit unit, ScreenOverlay screenOverlay)
        {
            rig = owner;
            trooper = unit;
            overlay = screenOverlay;

            arc = gameObject.AddComponent<LineRenderer>();
            arc.positionCount = ArcSegments;
            arc.widthCurve = new AnimationCurve(new Keyframe(0f, 0.012f), new Keyframe(1f, 0.03f));
            arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arc.enabled = false;

            var ring = VisualFactory.CreateMesh("Teleport Target", ModelLibrary.UnitRing(), null, VisualFactory.Additive(Palette.Holy));
            ring.transform.localScale = Vector3.one * 0.45f;
            marker = ring.transform;
            markerRenderer = ring.GetComponent<MeshRenderer>();
            ring.SetActive(false);
        }

        public void Tick()
        {
            var input = Hand.Input;
            if (input.GripDown) aiming = true;

            if (aiming)
            {
                UpdateArc();
                if (!input.GripHeld)
                {
                    aiming = false;
                    TryTeleport();
                }
            }

            arc.enabled = aiming;
            marker.gameObject.SetActive(aiming && valid);
        }

        public void Cancel()
        {
            aiming = false;
            arc.enabled = false;
            marker.gameObject.SetActive(false);
        }

        private void UpdateArc()
        {
            float range = Game.Balance.teleportRange;
            float speed = Mathf.Sqrt(range * Gravity);
            Vector3 position = Hand.Aim.position;
            Vector3 velocity = Hand.Aim.forward * speed;
            int count = ArcSegments;
            for (int i = 0; i < ArcSegments; i++)
            {
                points[i] = position;
                Vector3 next = position + velocity * ArcTimeStep;
                velocity += Vector3.down * Gravity * ArcTimeStep;
                if (next.y <= 0f)
                {
                    float t = position.y / Mathf.Max(0.0001f, position.y - next.y);
                    position = Vector3.Lerp(position, next, t);
                    count = i + 2;
                    break;
                }
                position = next;
            }
            count = Mathf.Min(count, ArcSegments);
            points[count - 1] = position;
            for (int i = count; i < ArcSegments; i++) points[i] = position;
            arc.SetPositions(points);

            target = FieldLayout.Flatten(position);
            Vector3 feet = FieldLayout.Flatten(rig.FeetPosition);
            if (FieldLayout.FlatDistance(target, feet) > range)
                target = feet + (target - feet).normalized * range;

            Vector3 resolved = Game.Towers.ResolveObstacles(target, 0.4f, null);
            bool landed = position.y <= 0.05f;
            valid = landed && FieldLayout.IsInside(target, 0.5f) && FieldLayout.FlatDistance(resolved, target) < 0.01f;

            bool ready = trooper.TeleportReady;
            Color color = !valid ? new Color(0.8f, 0.2f, 0.15f, 0.5f) : ready ? new Color(1f, 0.8f, 0.4f, 0.8f) : new Color(0.5f, 0.5f, 0.55f, 0.5f);
            arc.sharedMaterial = VisualFactory.Additive(color);
            markerRenderer.sharedMaterial = VisualFactory.Additive(color);
            marker.position = target + Vector3.up * 0.03f;
            marker.localScale = Vector3.one * (0.35f + 0.1f * trooper.TeleportCharge);
        }

        private void TryTeleport()
        {
            if (!valid || !trooper.TryConsumeTeleport())
            {
                SoundPlayer.PlayAt(SoundId.TeleportDenied, rig.Head.position, 0.5f);
                return;
            }
            overlay.Blink();
            Effects.Burst(EffectKind.HolySparkle, rig.FeetPosition + Vector3.up, 0.6f);
            rig.TeleportTo(target);
            SoundPlayer.PlayAt(SoundId.Teleport, rig.Head.position, 0.7f);
            Effects.Burst(EffectKind.Dust, target, 0.5f);
        }

        private void OnDestroy()
        {
            if (marker != null) Destroy(marker.gameObject);
        }
    }
}
