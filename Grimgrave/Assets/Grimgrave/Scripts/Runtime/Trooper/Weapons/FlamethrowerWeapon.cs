using Grimgrave.Audio;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Trooper.Weapons
{
    /// <summary>Hold the trigger to spray a short cone of fire.</summary>
    public sealed class FlamethrowerWeapon : Weapon
    {
        private const float TickInterval = 0.15f;
        private const float ConeAngle = 25f;
        private static readonly Vector3 Nozzle = new Vector3(0, 0.02f, 0.44f);

        private ParticleSystem stream;
        private AudioSource roar;
        private float tickTimer;

        protected override bool MountOnAim => true;

        protected override void OnCreated()
        {
            stream = Effects.CreateFlameStream(transform, Nozzle, Definition.range);
            roar = SoundPlayer.CreateLoop(SoundId.FireLoop, transform, 0.7f, 0.5f, 10f);
        }

        public override void Tick(float deltaTime)
        {
            bool firing = Hand.Input.TriggerHeld;
            if (firing && !stream.isEmitting)
            {
                stream.Play();
                roar.Play();
                SoundPlayer.PlayAt(SoundId.FireBurst, transform.position, 0.6f);
            }
            else if (!firing && stream.isEmitting)
            {
                Suspend();
            }
            if (!firing) return;

            Hand.Haptic(0.15f, deltaTime + 0.02f);
            tickTimer -= deltaTime;
            if (tickTimer > 0f) return;
            tickTimer = TickInterval;

            Vector3 origin = transform.TransformPoint(Nozzle);
            Vector3 forward = transform.forward;
            float range = Definition.range;
            float damage = Damage * TickInterval;
            CombatQueries.ForEachInSphere(origin + forward * range * 0.5f, range * 0.5f + 0.5f, target =>
            {
                Vector3 toTarget = target.HitCenter - origin;
                if (toTarget.magnitude > range + target.HitRadius) return;
                if (Vector3.Angle(forward, toTarget) > ConeAngle + 10f) return;
                Strike(target, damage, DamageType.Fire, target.HitCenter);
            });
        }

        public override void Suspend()
        {
            if (stream != null) stream.Stop();
            if (roar != null) roar.Stop();
        }
    }
}
