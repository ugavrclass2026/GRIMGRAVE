using System;
using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.Towers
{
    /// <summary>
    /// Owns the central tower, the ten building sites and the wall network, and answers questions about them.
    /// </summary>
    public sealed class TowerManager : MonoBehaviour
    {
        private const float PlacementClearance = 0.6f;

        private readonly List<TowerSite> sites = new List<TowerSite>();

        public CentralTower Core { get; private set; }
        public WallNetwork Walls { get; private set; }
        public IReadOnlyList<TowerSite> Sites => sites;

        public float GoldIncomeBonus { get; private set; }
        public float TowerDamageMultiplier { get; private set; } = 1f;
        public float TrooperDamageMultiplier { get; private set; } = 1f;
        public int ExtraWeaponSlots { get; private set; }

        /// <summary>Raised whenever any site changes state, moves or is upgraded.</summary>
        public event Action<TowerSite> SiteChanged;
        /// <summary>Raised when the commander's order at a site needs the trooper.</summary>
        public event Action<TowerSite> WorkRequested;

        public void Initialize(IReadOnlyList<Pose> ruins)
        {
            var coreObject = new GameObject("Central Tower") { layer = Layers.Field };
            coreObject.transform.SetParent(transform, false);
            Core = coreObject.AddComponent<CentralTower>();
            Core.Initialize();

            Walls = new GameObject("Walls").AddComponent<WallNetwork>();
            Walls.transform.SetParent(transform, false);

            for (int i = 0; i < ruins.Count; i++)
            {
                var go = new GameObject($"Site {i + 1}") { layer = Layers.Field };
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(ruins[i].position, ruins[i].rotation);
                var site = go.AddComponent<TowerSite>();
                site.Initialize(i, i);
                site.Changed += HandleSiteChanged;
                sites.Add(site);
            }
        }

        private void HandleSiteChanged(TowerSite site)
        {
            RecalculateBonuses();
            Walls.MarkDirty();
            if (site.AwaitsTrooper) WorkRequested?.Invoke(site);
            SiteChanged?.Invoke(site);
        }

        public void RecalculateBonuses()
        {
            float gold = 0f, towerBonus = 0f, trooperBonus = 0f;
            int slots = 0;
            foreach (var site in sites)
            {
                if (!site.IsActive) continue;
                switch (site.Behaviour)
                {
                    case GoldMineBehaviour mine:
                        gold += mine.GoldPerSecond;
                        towerBonus += mine.DamageBonus;
                        break;
                    case BarrackBehaviour barrack:
                        trooperBonus += barrack.TrooperDamageBonus;
                        if (barrack.GrantsExtraSlot) slots = 1;
                        break;
                }
            }
            GoldIncomeBonus = gold;
            TowerDamageMultiplier = 1f + towerBonus;
            TrooperDamageMultiplier = 1f + trooperBonus;
            ExtraWeaponSlots = slots;
        }

        // ---- Queries ----------------------------------------------------------------------------

        /// <summary>True while at least one tower of this type stands (lifted pieces still count).</summary>
        public bool HasBuilt(TowerType type)
        {
            foreach (var site in sites)
                if (site.IsBuilt && site.Definition.type == type) return true;
            return false;
        }

        public bool IsWeaponAvailable(WeaponType weapon)
        {
            var tower = Game.Database.TowerGranting(weapon);
            return tower != null && HasBuilt(tower.type);
        }

        public TowerSite NearestTargetableTower(Vector3 position, float maxDistance)
        {
            TowerSite best = null;
            float bestDistance = maxDistance;
            foreach (var site in sites)
            {
                if (!site.IsTargetable) continue;
                float distance = FieldLayout.FlatDistance(position, site.Position) - site.FootprintRadius;
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = site;
                }
            }
            return best;
        }

        /// <summary>Places where the trooper can change weapons: the central tower and every standing barrack.</summary>
        public void GetArsenalStations(List<Vector3> results)
        {
            results.Clear();
            results.Add(Core.RackPosition);
            foreach (var site in sites)
                if (site.IsActive && site.Definition.type == TowerType.Barrack)
                    results.Add(site.Position);
        }

        /// <summary>Pushes a moving ground body out of tower footprints it would otherwise walk through.</summary>
        public Vector3 ResolveObstacles(Vector3 position, float bodyRadius, IEnemyTarget ignore)
        {
            if (!ReferenceEquals(ignore, Core))
                position = PushOut(position, Vector3.zero, Core.Radius + bodyRadius);
            foreach (var site in sites)
            {
                if (ReferenceEquals(site, ignore) || site.IsHeld) continue;
                position = PushOut(position, site.Position, site.FootprintRadius * 0.85f + bodyRadius);
            }
            return position;
        }

        private static Vector3 PushOut(Vector3 position, Vector3 center, float radius)
        {
            Vector3 offset = FieldLayout.Flatten(position - center);
            float distance = offset.magnitude;
            if (distance >= radius) return position;
            if (distance < 0.001f) offset = Vector3.right;
            return FieldLayout.Flatten(center) + offset.normalized * radius + Vector3.up * position.y;
        }

        /// <summary>Applies the trooper's presence: building the nearest order, otherwise repairing.</summary>
        public void ApplyTrooperPresence(Vector3 position, float deltaTime)
        {
            float radius = Game.Balance.constructionRadius;
            TowerSite work = null, repair = null;
            float workDistance = radius, repairDistance = radius;
            foreach (var site in sites)
            {
                float distance = FieldLayout.FlatDistance(position, site.Position) - site.FootprintRadius;
                if (site.AwaitsTrooper && !site.IsHeld && distance <= workDistance)
                {
                    work = site;
                    workDistance = distance;
                }
                else if (site.NeedsRepair && distance <= repairDistance)
                {
                    repair = site;
                    repairDistance = distance;
                }
            }

            if (work != null) work.AddWork(deltaTime);
            else repair?.Repair(Game.Balance.repairPerSecond * deltaTime);
            CurrentWorkSite = work ?? repair;
        }

        /// <summary>The site the trooper is currently building or repairing, for feedback.</summary>
        public TowerSite CurrentWorkSite { get; private set; }

        /// <summary>
        /// Physical pieces setup: whether ten ruins could stand at these spots (inside the field, clear of the
        /// chapel and of each other).
        /// </summary>
        public bool ValidateRuinLayout(IReadOnlyList<Vector3> positions, out string reason)
        {
            float radius = Game.Balance.ruinFootprintRadius;
            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 p = FieldLayout.Flatten(positions[i]);
                if (!FieldLayout.IsInside(p, radius))
                {
                    reason = "A piece is outside the field";
                    return false;
                }
                if (FieldLayout.FlatDistance(p, Vector3.zero) < Core.Radius + radius + PlacementClearance)
                {
                    reason = "A piece is too close to the chapel";
                    return false;
                }
                for (int j = i + 1; j < positions.Count; j++)
                {
                    if (FieldLayout.FlatDistance(p, positions[j]) < radius * 2f + PlacementClearance)
                    {
                        reason = "Two pieces are too close together";
                        return false;
                    }
                }
            }
            reason = null;
            return true;
        }

        /// <summary>Physical pieces setup: stands the ten ruins where the real pieces are.</summary>
        public void PlaceRuins(IReadOnlyList<Vector3> positions)
        {
            for (int i = 0; i < sites.Count && i < positions.Count; i++)
                sites[i].PlaceRuin(positions[i]);
        }

        public bool ValidatePlacement(TowerSite site, Vector3 position, out string reason)
        {
            float radius = site.FootprintRadius;
            position = FieldLayout.Flatten(position);

            if (!FieldLayout.IsInside(position, radius))
            {
                reason = "Outside the field";
                return false;
            }
            if (FieldLayout.FlatDistance(position, Vector3.zero) < Core.Radius + radius + PlacementClearance)
            {
                reason = "Too close to the central tower";
                return false;
            }
            foreach (var other in sites)
            {
                if (other == site) continue;
                if (FieldLayout.FlatDistance(position, other.Position) < radius + other.FootprintRadius + PlacementClearance)
                {
                    reason = "Blocked by another building";
                    return false;
                }
            }
            foreach (var enemy in Game.Enemies.Alive)
            {
                if (!enemy.IsFlying && FieldLayout.FlatDistance(position, enemy.GroundPosition) < radius + enemy.Definition.bodyRadius + PlacementClearance)
                {
                    reason = "Enemies are in the way";
                    return false;
                }
            }
            var trooper = Game.Trooper;
            if (trooper != null && !trooper.IsDead && FieldLayout.FlatDistance(position, trooper.Position) < radius + 0.8f)
            {
                reason = "The trooper is standing there";
                return false;
            }
            reason = null;
            return true;
        }
    }
}
