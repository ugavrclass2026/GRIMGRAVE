using System.Collections.Generic;
using Grimgrave.Audio;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Enemies;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Towers
{
    /// <summary>Shoots arrows at the most advanced enemy. Upgrades add fire or poison.</summary>
    public sealed class ArcherBehaviour : TowerBehaviour
    {
        private const float ArrowSpeed = 34f;

        /// <summary>Several archer towers firing together make one volley sound, not a rattle of them.</summary>
        private const float VolleySoundGap = 0.18f;
        private static float lastVolleySound = -1f;

        public ArcherBehaviour(TowerSite site) : base(site) { }

        protected override bool TryAttack()
        {
            var target = FindTarget(TargetPriority.MostAdvanced);
            if (target == null) return false;

            bool fire = Upgrade == UpgradePath.A;
            bool poison = Upgrade == UpgradePath.B;
            float damage = Damage;
            float fireDamage = Balance.fireArrowDamage * Game.Towers.TowerDamageMultiplier;
            float poisonFraction = Balance.poisonMaxHealthFraction;

            RaiseFired(target.HitCenter);
            if (Time.time - lastVolleySound > VolleySoundGap || Time.time < lastVolleySound)
            {
                lastVolleySound = Time.time;
                SoundPlayer.PlayField(SoundId.BowRelease, Position + Vector3.up * 5f, 0.3f, Random.Range(0.92f, 1.08f));
            }
            Projectile.Homing(ModelLibrary.Arrow(fire, poison), Muzzle(Vector3.up * 5f), target, ArrowSpeed, impact =>
            {
                if (!(impact.Target is Enemy enemy)) return;
                enemy.TakeDamage(new DamageInfo(damage, DamageType.Physical, DamageSource.Tower, impact.Point));
                if (fire && enemy.IsAlive)
                    enemy.TakeDamage(new DamageInfo(fireDamage, DamageType.Fire, DamageSource.Tower, impact.Point));
                if (poison && enemy.IsAlive)
                {
                    enemy.TakeDamage(new DamageInfo(enemy.Health.Max * poisonFraction, DamageType.True, DamageSource.Tower, impact.Point));
                    Effects.Burst(EffectKind.PoisonPuff, impact.Point, 0.6f);
                }
                SoundPlayer.PlayField(SoundId.ArrowHit, impact.Point, 0.35f);
            });
            return true;
        }
    }

    /// <summary>Forms walls with other outposts in range. Shrugs off part of all damage.</summary>
    public sealed class WallOutpostBehaviour : TowerBehaviour
    {
        public WallOutpostBehaviour(TowerSite site) : base(site) { }

        public override float Range => Definition.range + (Upgrade == UpgradePath.A ? Balance.largerWallsRangeBonus : 0f);

        public override float IncomingDamageMultiplier =>
            (1f - Balance.wallDamageReduction) * (Upgrade == UpgradePath.B ? 1f - Balance.strongerWallsReduction : 1f);

        public bool Reinforced => Upgrade == UpgradePath.B;

        public override void OnUpgraded() => Game.Towers.Walls.MarkDirty();
    }

    /// <summary>Lobs tar at ground enemies, slowing them and priming them for fire.</summary>
    public sealed class TarFlingerBehaviour : TowerBehaviour
    {
        private const float SplashRadius = 2.2f;
        private const float FlightTime = 0.9f;

        public TarFlingerBehaviour(TowerSite site) : base(site) { }

        public override float Range => Definition.range + (Upgrade == UpgradePath.B ? Balance.largeNozzleRangeBonus : 0f);

        public override float AttackInterval =>
            base.AttackInterval / (Upgrade == UpgradePath.B ? Balance.largeNozzleRateMultiplier : 1f);

        protected override bool TryAttack()
        {
            var target = FindTarget(TargetPriority.MostAdvanced, e => !e.IsFlying && !e.IsTarred)
                         ?? FindTarget(TargetPriority.MostAdvanced, e => !e.IsFlying);
            if (target == null) return false;

            Vector3 landing = target.GroundPosition + target.Velocity * FlightTime;
            float slow = Upgrade == UpgradePath.A ? Balance.stickyTarSlow : Balance.tarSlow;
            float duration = Balance.tarDuration;

            RaiseFired(landing);
            SoundPlayer.PlayField(SoundId.CatapultThrow, Position, 0.5f);
            Projectile.Lob(ModelLibrary.TarGlob(), Muzzle(Vector3.up * 2.5f), landing, FlightTime, 3f, impact =>
            {
                SplashTar(impact.Point, SplashRadius, slow, duration);
            });
            return true;
        }

        public static void SplashTar(Vector3 point, float radius, float slow, float duration)
        {
            var hits = new List<Enemy>();
            Game.Enemies.QueryRadius(point, radius, hits);
            foreach (var enemy in hits)
                enemy.ApplyTar(slow, duration);
            Effects.Burst(EffectKind.TarSplat, point, radius / 2f);
            SoundPlayer.PlayField(SoundId.TarSplat, point, 0.6f);
        }
    }

    /// <summary>Sprays fire over a group of nearby enemies.</summary>
    public sealed class ScorcherBehaviour : TowerBehaviour
    {
        private readonly List<Enemy> buffer = new List<Enemy>();

        public ScorcherBehaviour(TowerSite site) : base(site) { }

        public override float Range => Definition.range + (Upgrade == UpgradePath.A ? Balance.biggerSprayRangeBonus : 0f);

        private int MaxTargets => Upgrade == UpgradePath.A ? Balance.biggerSprayMaxTargets : Balance.scorcherMaxTargets;

        protected override bool TryAttack()
        {
            buffer.Clear();
            Game.Enemies.QueryRadius(Position, Range, buffer);
            if (buffer.Count == 0) return false;

            buffer.Sort((a, b) => (a.GroundPosition - Position).sqrMagnitude.CompareTo((b.GroundPosition - Position).sqrMagnitude));
            int count = Mathf.Min(MaxTargets, buffer.Count);
            Vector3 center = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var enemy = buffer[i];
                center += enemy.HitCenter;
                enemy.TakeDamage(new DamageInfo(Damage, DamageType.Fire, DamageSource.Tower, enemy.HitCenter));
                if (Upgrade == UpgradePath.B && enemy.IsAlive)
                    enemy.ApplyBurn(Balance.stickyFireDamagePerSecond, Balance.stickyFireDuration);
            }
            center /= count;

            RaiseFired(center);
            Vector3 muzzle = Muzzle(Vector3.up * 2.3f);
            Effects.FlameJet(muzzle, center - muzzle, Range, 0.6f);
            SoundPlayer.PlayField(SoundId.FireBurst, muzzle, 0.7f);
            return true;
        }
    }

    /// <summary>Adds gold income, or with the war mine upgrade boosts every damage-dealing tower.</summary>
    public sealed class GoldMineBehaviour : TowerBehaviour
    {
        private float sparkleTimer;

        public GoldMineBehaviour(TowerSite site) : base(site) { }

        public float GoldPerSecond => Upgrade == UpgradePath.B
            ? 0f
            : Balance.goldMineBonusPerSecond + (Upgrade == UpgradePath.A ? Balance.betterMiningBonusPerSecond : 0f);

        public float DamageBonus => Upgrade == UpgradePath.B ? Balance.warMineDamageBonus : 0f;

        public override void Tick(float deltaTime)
        {
            sparkleTimer -= deltaTime;
            if (sparkleTimer > 0f) return;
            sparkleTimer = Random.Range(2.5f, 4f);
            Effects.Burst(Upgrade == UpgradePath.B ? EffectKind.Sparks : EffectKind.GoldSparkle, Position + new Vector3(0, 0.8f, 1.5f), 0.7f);
            SoundPlayer.PlayField(Upgrade == UpgradePath.B ? SoundId.Anvil : SoundId.Pickaxe, Position, 0.35f);
        }

        public override void OnUpgraded() => Game.Towers.RecalculateBonuses();
    }

    /// <summary>A second arsenal for the trooper. Upgrades sharpen weapons or add a carry slot.</summary>
    public sealed class BarrackBehaviour : TowerBehaviour
    {
        public BarrackBehaviour(TowerSite site) : base(site) { }

        public float TrooperDamageBonus => Upgrade == UpgradePath.A ? Balance.sharperWeaponsBonus : 0f;
        public bool GrantsExtraSlot => Upgrade == UpgradePath.B;

        public override void OnUpgraded() => Game.Towers.RecalculateBonuses();
    }

    /// <summary>Burns every enemy in its radius with holy light; upgrades soothe the trooper or strip armor.</summary>
    public sealed class HolyFountainBehaviour : TowerBehaviour
    {
        private readonly List<Enemy> buffer = new List<Enemy>();
        private float pulseTimer;

        public HolyFountainBehaviour(TowerSite site) : base(site) { }

        protected override bool TryAttack()
        {
            buffer.Clear();
            Game.Enemies.QueryRadius(Position, Range, buffer);
            float interval = AttackInterval;
            foreach (var enemy in buffer)
            {
                if (Upgrade == UpgradePath.B)
                    enemy.ApplyArmorReduction(Balance.cleansingArmorMultiplier, interval * 2f);
                enemy.TakeDamage(new DamageInfo(Damage, DamageType.Holy, DamageSource.Tower, enemy.HitCenter));
            }

            var trooper = Game.Trooper;
            if (Upgrade == UpgradePath.A && trooper != null && trooper.IsTargetable &&
                World.FieldLayout.FlatDistance(trooper.Position, Position) <= Range)
                trooper.ApplySoothing(interval * 2f);

            pulseTimer -= interval;
            if (pulseTimer <= 0f)
            {
                pulseTimer = 2.5f;
                Effects.Ring(Position + Vector3.up * 0.1f, Range, Palette.Holy, 1.2f);
                if (buffer.Count > 0) SoundPlayer.PlayField(SoundId.HolyHum, Position, 0.4f);
            }
            return true;
        }
    }

    /// <summary>Fires huge stakes at the toughest enemy in range.</summary>
    public sealed class ExecutorBehaviour : TowerBehaviour
    {
        private const float StakeSpeed = 42f;

        public ExecutorBehaviour(TowerSite site) : base(site) { }

        public override float AttackInterval =>
            base.AttackInterval * (Upgrade == UpgradePath.A ? Balance.finisherIntervalMultiplier : 1f);

        protected override bool TryAttack()
        {
            var target = FindTarget(TargetPriority.HighestHealth);
            if (target == null) return false;

            bool finisher = Upgrade == UpgradePath.A;
            bool piercer = Upgrade == UpgradePath.B;
            float damage = Damage * (piercer ? Balance.piercerDamageMultiplier : 1f);
            int maxTargets = piercer ? 1 + Balance.piercerExtraTargets : 1;

            Vector3 muzzle = Muzzle(Vector3.up * 1.6f);
            Vector3 direction = target.HitCenter - muzzle;
            RaiseFired(target.HitCenter);
            SoundPlayer.PlayField(SoundId.BallistaFire, muzzle, 0.9f);
            Projectile.Piercing(ModelLibrary.Stake(true), muzzle, direction, StakeSpeed, Range + 8f, maxTargets, 0.25f, impact =>
            {
                if (!(impact.Target is Enemy enemy)) return;
                if (finisher) enemy.Execute(impact.Point);
                else enemy.TakeDamage(new DamageInfo(damage, DamageType.Physical, DamageSource.Tower, impact.Point));
                Effects.Burst(EffectKind.Blood, impact.Point, 1f);
                SoundPlayer.PlayField(SoundId.StakeHit, impact.Point, 0.8f);
            });
            return true;
        }
    }
}
