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

        public override void OnDrawn()
        {
            previousTip = Tip; // no phantom swing from wherever the hand was while it was put away
            recentlyHit.Clear();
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
}
