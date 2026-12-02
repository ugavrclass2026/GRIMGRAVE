using Grimgrave.Audio;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Towers;
using Grimgrave.Visuals;
using Grimgrave.World;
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

    /// <summary>
    /// Tar bombs and holy water: hold the trigger to draw one, throw with a natural arm motion and let go.
    /// Holy water thrown at your own feet heals and recharges your teleport.
    /// </summary>
    public sealed class ThrowableWeapon : Weapon
    {
        private const float ThrowBoost = 1.35f;
        private const float SelfSplashRadius = 2.5f;
        private const float HolyWaterHeal = 30f;

        private bool holding;
        private float cooldown;

        private bool IsTar => Definition.type == WeaponType.TarBomb;

        protected override void OnCreated()
        {
            Model.SetActive(false);
        }

        public override void Tick(float deltaTime)
        {
            cooldown -= deltaTime;
            if (!holding && Hand.Input.TriggerDown && cooldown <= 0f)
            {
                holding = true;
                Model.SetActive(true);
                Hand.Haptic(0.2f, 0.03f);
            }
            if (holding && !Hand.Input.TriggerHeld) Throw();
        }

        private void Throw()
        {
            holding = false;
            Model.SetActive(false);
            cooldown = Definition.cooldown;

            Vector3 velocity = Hand.Velocity * ThrowBoost;
            if (velocity.magnitude < 1.5f) velocity = Hand.Aim.forward * 1.5f;
            Vector3 start = Model.transform.position;
            var type = Definition.type;
            float damage = Damage;
            float radius = Definition.range;

            Projectile.Ballistic(ModelLibrary.Weapon(type), start, velocity, 1f, 0.08f, 540f, impact =>
            {
                if (type == WeaponType.TarBomb) TarImpact(impact.Point, radius);
                else HolyImpact(impact.Point, radius, damage);
            });
            SoundPlayer.PlayAt(SoundId.Throw, start, 0.6f);
        }

        private static void TarImpact(Vector3 point, float radius)
        {
            TarFlingerBehaviour.SplashTar(point, radius, Game.Balance.tarSlow, Game.Balance.tarDuration);
            SoundPlayer.PlayAt(SoundId.GlassShatter, point, 0.4f, 0.7f);
        }

        private static void HolyImpact(Vector3 point, float radius, float damage)
        {
            CombatQueries.ForEachInSphere(point, radius, target =>
                target.TakeDamage(new DamageInfo(damage, DamageType.Holy, DamageSource.Trooper, target.HitCenter)));
            Effects.Burst(EffectKind.HolySparkle, point, radius);
            Effects.Ring(point + Vector3.up * 0.05f, radius, Palette.Holy, 0.8f);
            SoundPlayer.PlayAt(SoundId.HolySplash, point, 0.9f);

            var trooper = Game.Trooper;
            if (trooper != null && !trooper.IsDead && FieldLayout.FlatDistance(trooper.Position, point) <= SelfSplashRadius)
            {
                trooper.Heal(HolyWaterHeal);
                trooper.RefillTeleport();
                SoundPlayer.PlayAt(SoundId.Heal, trooper.Body.HeadPosition, 0.7f);
            }
        }

        public override void Suspend()
        {
            holding = false;
            if (Model != null) Model.SetActive(false);
        }
    }
}
