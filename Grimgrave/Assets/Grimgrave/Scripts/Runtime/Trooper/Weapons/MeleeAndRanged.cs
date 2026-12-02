using System.Collections.Generic;
using Grimgrave.Audio;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Trooper.Weapons
{
    /// <summary>Swing it. Damage lands when the blade moves fast enough through a target.</summary>
    public sealed class SwordWeapon : Weapon
    {
        private const float StrikeSpeed = 2.4f;
        private const float WhooshSpeed = 4.5f;
        private const float BladeRadius = 0.1f;
        private static readonly float[] BladeSamples = { 0.35f, 0.6f, 0.82f, 1.0f };

        private readonly Dictionary<IHittable, float> recentlyHit = new Dictionary<IHittable, float>();
        private readonly List<IHittable> expired = new List<IHittable>();
        private Vector3 previousTip;
        private float whooshCooldown;

        protected override void OnCreated()
        {
            previousTip = Tip;
        }

        private Vector3 Tip => transform.TransformPoint(new Vector3(0, 0, ModelLibrary.SwordReach));

        public override void Tick(float deltaTime)
        {
            Vector3 tip = Tip;
            float speed = (tip - previousTip).magnitude / Mathf.Max(deltaTime, 0.0001f);
            previousTip = tip;

            whooshCooldown -= deltaTime;
            if (speed > WhooshSpeed && whooshCooldown <= 0f)
            {
                whooshCooldown = 0.35f;
                SoundPlayer.PlayAt(SoundId.SwordSwing, tip, 0.5f, Mathf.Clamp(speed / 7f, 0.8f, 1.3f));
            }

            expired.Clear();
            foreach (var pair in recentlyHit)
                if (Time.time - pair.Value > Definition.cooldown) expired.Add(pair.Key);
            foreach (var target in expired) recentlyHit.Remove(target);

            if (speed < StrikeSpeed) return;
            foreach (float fraction in BladeSamples)
            {
                Vector3 point = transform.TransformPoint(new Vector3(0, 0, ModelLibrary.SwordReach * fraction));
                CombatQueries.ForEachInSphere(point, BladeRadius, target =>
                {
                    if (recentlyHit.ContainsKey(target)) return;
                    recentlyHit[target] = Time.time;
                    float damage = Damage * Mathf.Clamp(speed / 5f, 0.8f, 1.4f);
                    Strike(target, damage, DamageType.Physical, point);
                    SoundPlayer.PlayAt(SoundId.SwordHit, point, 0.8f);
                    Effects.Burst(EffectKind.Blood, point, 0.8f);
                    Hand.Haptic(0.8f, 0.08f);
                });
            }
        }
    }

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
            SoundPlayer.PlayAt(SoundId.BowRelease, start, 0.8f);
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

    /// <summary>Point and shoot. Reloads a stake every ten seconds, even while holstered.</summary>
    public sealed class CrossbowWeapon : Weapon
    {
        private const float BoltSpeed = 60f;
        private GameObject loadedBolt;
        private Transform reloadGem;

        protected override bool MountOnAim => true;

        protected override void OnCreated()
        {
            loadedBolt = VisualFactory.CreateMesh("Bolt", ModelLibrary.Stake(false), Model.transform);
            loadedBolt.transform.localPosition = new Vector3(0, 0.02f, 0.18f);
            var gem = VisualFactory.CreateMesh("Reload", ModelLibrary.UnitSphere(), Model.transform, VisualFactory.Additive(Palette.Holy));
            gem.transform.localPosition = new Vector3(0, 0.05f, -0.05f);
            reloadGem = gem.transform;
        }

        public override void Tick(float deltaTime)
        {
            var arsenal = Trooper.Arsenal;
            loadedBolt.SetActive(arsenal.CrossbowLoaded);
            float progress = 1f - arsenal.CrossbowReload / Definition.cooldown;
            reloadGem.localScale = Vector3.one * Mathf.Lerp(0.005f, 0.025f, progress);

            if (!Hand.Input.TriggerDown) return;
            if (!arsenal.CrossbowLoaded)
            {
                SoundPlayer.PlayAt(SoundId.TeleportDenied, transform.position, 0.4f, 1.6f);
                return;
            }

            arsenal.FireCrossbow(Definition.cooldown);
            float damage = Damage;
            Vector3 start = transform.TransformPoint(new Vector3(0, 0.02f, 0.35f));
            Projectile.Ballistic(ModelLibrary.Stake(false), start, transform.forward * BoltSpeed, 0.25f, 0.08f, 0f, impact =>
            {
                if (impact.Target != null)
                {
                    Strike(impact.Target, damage, DamageType.Physical, impact.Point);
                    Effects.Burst(EffectKind.Blood, impact.Point, 1.2f);
                }
                SoundPlayer.PlayAt(SoundId.StakeHit, impact.Point, 0.8f);
            });
            SoundPlayer.PlayAt(SoundId.CrossbowShot, start, 0.9f);
            Hand.Haptic(0.9f, 0.1f);
        }
    }
}
