using System.Collections.Generic;
using System.Linq;
using Grimgrave.Core;
using Grimgrave.FieldEvents;
using Grimgrave.Towers;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.AI
{
    /// <summary>
    /// Stands in for a human commander while the player is the trooper: orders towers following a sensible
    /// build plan, buys upgrades with spare gold, and pings events so the trooper knows where to go.
    /// </summary>
    public sealed class AICommander : MonoBehaviour
    {
        private const float DecisionInterval = 2.5f;
        private const int MaxOpenOrders = 2;
        private const int UpgradeReserve = 40;

        private static readonly TowerType[] BuildPlan =
        {
            TowerType.ArcherOutpost, TowerType.WallOutpost, TowerType.WallOutpost, TowerType.GoldMine,
            TowerType.Scorcher, TowerType.ArcherOutpost, TowerType.TarFlinger, TowerType.HolyFountain,
            TowerType.Barrack, TowerType.Executor
        };

        private float timer = 4f;
        private int planIndex;

        private void Start()
        {
            Game.Events.EventStarted += PingEvent;
        }

        private void PingEvent(FieldEvent fieldEvent) => Game.Pings.Place(fieldEvent.Position);

        private void Update()
        {
            if (!Game.IsRunning || !Game.Manager.HasStarted) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = DecisionInterval;

            int openOrders = Game.Towers.Sites.Count(s => s.AwaitsTrooper);
            if (openOrders >= MaxOpenOrders) return;

            if (planIndex < BuildPlan.Length && TryBuildNext()) return;
            TryUpgrade();
        }

        private bool TryBuildNext()
        {
            var tower = Game.Database.Get(BuildPlan[planIndex]);
            if (!Game.Economy.CanAfford(tower.cost)) return true;

            var site = ChooseSite(tower.type);
            if (site == null)
            {
                planIndex = BuildPlan.Length;
                return false;
            }
            if (site.TryOrder(tower)) planIndex++;
            return true;
        }

        /// <summary>Inner ruins first; walls pair up with an existing wall outpost when possible.</summary>
        private static TowerSite ChooseSite(TowerType type)
        {
            var ruins = Game.Towers.Sites.Where(s => s.State == SiteState.Ruin).ToList();
            if (ruins.Count == 0) return null;

            if (type == TowerType.WallOutpost)
            {
                var wall = Game.Towers.Sites.FirstOrDefault(s => (s.IsBuilt && s.Definition.type == TowerType.WallOutpost) ||
                                                                 (s.State == SiteState.Ordered && s.PendingDefinition.type == TowerType.WallOutpost));
                if (wall != null)
                    return ruins.OrderBy(r => FieldLayout.FlatDistance(r.Position, wall.Position)).First();
            }

            var incoming = Game.Waves.CurrentPlan?.SpawnPoints.FirstOrDefault() ?? Vector3.forward * 30f;
            return ruins.OrderBy(r => r.Position.magnitude * 0.6f + FieldLayout.FlatDistance(r.Position, incoming) * 0.4f).First();
        }

        private void TryUpgrade()
        {
            int cost = Game.Balance.upgradeCost;
            if (!Game.Economy.CanAfford(cost + UpgradeReserve)) return;
            var candidates = new List<TowerSite>(Game.Towers.Sites.Where(s => s.CanUpgrade && s.IsActive));
            if (candidates.Count == 0) return;
            var site = candidates[Random.Range(0, candidates.Count)];
            site.TryOrderUpgrade(Random.value < 0.5f ? UpgradePath.A : UpgradePath.B);
        }
    }
}
