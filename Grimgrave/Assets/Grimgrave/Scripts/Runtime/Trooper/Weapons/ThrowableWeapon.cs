using Grimgrave.Audio;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Towers;
using Grimgrave.Visuals;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.Trooper.Weapons
{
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
