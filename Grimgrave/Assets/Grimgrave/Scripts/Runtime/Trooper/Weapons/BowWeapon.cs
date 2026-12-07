using Grimgrave.Audio;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Trooper.Weapons
{
    /// <summary>
    /// Held in the weapon hand. Pinch the string with the other hand's trigger, pull back and let go to loose.
    /// </summary>
    public sealed class BowWeapon : Weapon
    {
        private const float MaxDraw = 0.6f;
        private const float GrabRadius = 0.22f;
        private const float MinSpeed = 12f;
        private const float MaxSpeed = 48f;

        private LineRenderer bowString;
        private GameObject nockedArrow;
        private bool drawing;
        private float draw;
        private float lastHapticDraw;
        private float cooldown;

        protected override void OnCreated()
        {
            bowString = gameObject.AddComponent<LineRenderer>();
            bowString.positionCount = 3;
            bowString.widthMultiplier = 0.004f;
            bowString.sharedMaterial = VisualFactory.Opaque(Palette.Bone);
            bowString.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            nockedArrow = VisualFactory.CreateMesh("Arrow", ModelLibrary.Arrow(false, false), null);
            nockedArrow.SetActive(false);
        }

        private Vector3 NockRest => Model.transform.TransformPoint(new Vector3(0, 0, -0.1f));
        private Vector3 TopTip => Model.transform.TransformPoint(new Vector3(0, ModelLibrary.BowHalfHeight, -0.1f));
        private Vector3 BottomTip => Model.transform.TransformPoint(new Vector3(0, -ModelLibrary.BowHalfHeight, -0.1f));

        public override void Tick(float deltaTime)
        {
            cooldown -= deltaTime;
            Vector3 gripPosition = Hand.Grip.position;
            Vector3 stringHand = OffHand.Grip.position;

            if (!drawing && OffHand.Input.TriggerDown && cooldown <= 0f &&
                Vector3.Distance(stringHand, NockRest) < GrabRadius + 0.1f)
            {
                drawing = true;
                lastHapticDraw = 0f;
                SoundPlayer.PlayAt(SoundId.BowDraw, gripPosition, 0.5f);
            }

            Vector3 forward;
            if (drawing)
            {
                Vector3 pull = gripPosition - stringHand;
                forward = pull.sqrMagnitude > 0.0001f ? pull.normalized : Hand.Aim.forward;
                draw = Mathf.Clamp01((pull.magnitude - 0.1f) / MaxDraw);
                if (draw - lastHapticDraw > 0.12f)
                {
                    lastHapticDraw = draw;
                    OffHand.Haptic(0.1f + draw * 0.3f, 0.02f);
                }
            }
            else
            {
                forward = Hand.Aim.forward;
                draw = 0f;
            }

            Vector3 up = Vector3.ProjectOnPlane(Hand.Grip.up, forward);
            if (up.sqrMagnitude < 0.0001f) up = Vector3.up;
            Model.transform.rotation = Quaternion.LookRotation(forward, up);
            Model.transform.position = gripPosition;

            Vector3 nock = drawing ? stringHand : NockRest;
            bowString.SetPosition(0, TopTip);
            bowString.SetPosition(1, nock);
            bowString.SetPosition(2, BottomTip);

            nockedArrow.SetActive(drawing);
            if (drawing)
            {
                nockedArrow.transform.SetPositionAndRotation(nock + forward * 0.7f, Quaternion.LookRotation(forward, up));
                if (!OffHand.Input.TriggerHeld) Loose(forward);
            }
        }

        private void Loose(Vector3 forward)
        {
            drawing = false;
            nockedArrow.SetActive(false);
            if (draw < 0.15f) return;

            cooldown = Definition.cooldown;
            float strength = draw;
            float damage = Damage * strength;
            Vector3 start = Model.transform.position + forward * 0.1f;
            Projectile.Ballistic(ModelLibrary.Arrow(false, false), start, forward * Mathf.Lerp(MinSpeed, MaxSpeed, strength), 1f, 0.05f, 0f,
                impact =>
                {
                    if (impact.Target != null)
                    {
                        Strike(impact.Target, damage, DamageType.Physical, impact.Point);
                        Effects.Burst(EffectKind.Blood, impact.Point, 0.6f);
                    }
                    SoundPlayer.PlayAt(SoundId.ArrowHit, impact.Point, 0.6f);
                });
            SoundPlayer.PlayAt(SoundId.BowRelease, start, 0.65f);
            Hand.Haptic(0.6f, 0.06f);
            OffHand.Haptic(0.4f, 0.04f);
        }

        public override void Suspend()
        {
            drawing = false;
            if (nockedArrow != null) nockedArrow.SetActive(false);
        }

        private void OnDestroy()
        {
            if (nockedArrow != null) Destroy(nockedArrow);
        }
    }
}
