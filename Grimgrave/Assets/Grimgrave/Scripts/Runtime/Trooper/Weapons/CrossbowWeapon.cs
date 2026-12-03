using Grimgrave.Audio;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Trooper.Weapons
{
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
