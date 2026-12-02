using Grimgrave.Core;
using Grimgrave.Enemies;
using UnityEngine;

namespace Grimgrave.Towers
{
    /// <summary>
    /// What a built tower does each frame while active. Subclasses implement one tower type each.
    /// </summary>
    public abstract class TowerBehaviour
    {
        protected readonly TowerSite Site;
        protected float cooldown;

        protected TowerBehaviour(TowerSite site)
        {
            Site = site;
            cooldown = 1f / Mathf.Max(0.01f, site.Definition.attacksPerSecond) * Random.Range(0.2f, 1f);
        }

        protected TowerDefinition Definition => Site.Definition;
        protected BalanceSettings Balance => Game.Balance;
        protected UpgradePath Upgrade => Site.Upgrade;
        protected Vector3 Position => Site.Position;

        /// <summary>Damage after global multipliers such as war mines.</summary>
        protected float Damage => Definition.damage * Game.Towers.TowerDamageMultiplier;

        public virtual float Range => Definition.range;
        public virtual float AttackInterval => 1f / Mathf.Max(0.01f, Definition.attacksPerSecond);
        public virtual float IncomingDamageMultiplier => 1f;

        /// <summary>Raised when the tower attacks, so visuals can aim and recoil.</summary>
        public event System.Action<Vector3> Fired;

        public virtual void Tick(float deltaTime)
        {
            if (Definition.attacksPerSecond <= 0f) return;
            cooldown -= deltaTime;
            if (cooldown > 0f) return;
            if (TryAttack()) cooldown = AttackInterval;
            else cooldown = 0.15f;
        }

        /// <returns>True when an attack was made and the cooldown should restart.</returns>
        protected virtual bool TryAttack() => false;

        public virtual void OnUpgraded() { }

        protected void RaiseFired(Vector3 target) => Fired?.Invoke(target);

        /// <summary>Muzzle position in world space, from the field visual when there is one.</summary>
        protected Vector3 Muzzle(Vector3 fallbackOffset)
        {
            var visual = Site.GetComponent<TowerSiteVisual>();
            return visual != null && visual.HasMuzzle ? visual.MuzzlePosition : Position + fallbackOffset;
        }

        protected Enemy FindTarget(TargetPriority priority, System.Predicate<Enemy> filter = null) =>
            Game.Enemies.FindTarget(Position, Range, priority, filter);

        public static TowerBehaviour Create(TowerSite site)
        {
            switch (site.Definition.type)
            {
                case TowerType.ArcherOutpost: return new ArcherBehaviour(site);
                case TowerType.WallOutpost: return new WallOutpostBehaviour(site);
                case TowerType.TarFlinger: return new TarFlingerBehaviour(site);
                case TowerType.Scorcher: return new ScorcherBehaviour(site);
                case TowerType.GoldMine: return new GoldMineBehaviour(site);
                case TowerType.Barrack: return new BarrackBehaviour(site);
                case TowerType.HolyFountain: return new HolyFountainBehaviour(site);
                default: return new ExecutorBehaviour(site);
            }
        }
    }
}
