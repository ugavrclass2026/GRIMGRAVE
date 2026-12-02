using Grimgrave.Core;
using Grimgrave.World;

namespace Grimgrave.Enemies
{
    /// <summary>
    /// Decides what an enemy attacks. One subclass per behaviour in the design.
    /// </summary>
    public abstract class EnemyBrain
    {
        protected readonly Enemy Self;

        protected EnemyBrain(Enemy self)
        {
            Self = self;
        }

        /// <summary>Juggernauts route around walls with the navmesh instead of breaking through.</summary>
        public virtual bool UsesPathfinding => false;

        public abstract IEnemyTarget ChooseTarget();

        protected static IEnemyTarget Core => Game.Towers.Core;

        public static EnemyBrain Create(Enemy enemy)
        {
            switch (enemy.Definition.behaviour)
            {
                case EnemyBehaviour.Juggernaut: return new JuggernautBrain(enemy);
                case EnemyBehaviour.HuntTrooper: return new TrooperHunterBrain(enemy);
                case EnemyBehaviour.HuntTowers: return new TowerHunterBrain(enemy);
                default: return new CoreSeekerBrain(enemy);
            }
        }
    }

    /// <summary>Heads for the central tower but turns on any tower or trooper that comes close.</summary>
    public sealed class CoreSeekerBrain : EnemyBrain
    {
        private const float LeashMultiplier = 2.5f;
        private IEnemyTarget distraction;

        public CoreSeekerBrain(Enemy self) : base(self) { }

        public override IEnemyTarget ChooseTarget()
        {
            float range = Self.Definition.distractionRange;
            if (distraction != null && distraction.IsTargetable &&
                FieldLayout.FlatDistance(Self.GroundPosition, distraction.GetAttackPoint(Self.GroundPosition)) <= range * LeashMultiplier)
                return distraction;

            distraction = null;
            float best = range;
            var tower = Game.Towers.NearestTargetableTower(Self.GroundPosition, range);
            if (tower != null)
            {
                distraction = tower;
                best = FieldLayout.FlatDistance(Self.GroundPosition, tower.GetAttackPoint(Self.GroundPosition));
            }

            var trooper = Game.Trooper;
            if (trooper != null && trooper.IsTargetable &&
                FieldLayout.FlatDistance(Self.GroundPosition, trooper.Position) <= best)
                distraction = trooper;

            return distraction ?? Core;
        }
    }

    /// <summary>Marches on the central tower, ignoring everything and walking around walls.</summary>
    public sealed class JuggernautBrain : EnemyBrain
    {
        public JuggernautBrain(Enemy self) : base(self) { }
        public override bool UsesPathfinding => true;
        public override IEnemyTarget ChooseTarget() => Core;
    }

    /// <summary>Runs down the trooper; while the trooper is dead it attacks the nearest building.</summary>
    public sealed class TrooperHunterBrain : EnemyBrain
    {
        public TrooperHunterBrain(Enemy self) : base(self) { }

        public override IEnemyTarget ChooseTarget()
        {
            var trooper = Game.Trooper;
            if (trooper != null && trooper.IsTargetable) return trooper;
            return NearestBuilding();
        }

        private IEnemyTarget NearestBuilding()
        {
            var tower = Game.Towers.NearestTargetableTower(Self.GroundPosition, float.MaxValue);
            if (tower == null) return Core;
            float towerDistance = FieldLayout.FlatDistance(Self.GroundPosition, tower.GetAttackPoint(Self.GroundPosition));
            float coreDistance = FieldLayout.FlatDistance(Self.GroundPosition, Core.GetAttackPoint(Self.GroundPosition));
            return towerDistance < coreDistance ? tower : Core;
        }
    }

    /// <summary>Hunts the closest defensive tower (anything but the central tower).</summary>
    public sealed class TowerHunterBrain : EnemyBrain
    {
        public TowerHunterBrain(Enemy self) : base(self) { }

        public override IEnemyTarget ChooseTarget()
        {
            var tower = Game.Towers.NearestTargetableTower(Self.GroundPosition, float.MaxValue);
            return tower != null ? tower : Core;
        }
    }
}
