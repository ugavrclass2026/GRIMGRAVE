using System.Linq;
using Grimgrave.Commander;
using Grimgrave.Core;
using Grimgrave.Enemies;
using Grimgrave.FieldEvents;
using Grimgrave.Trooper;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.AI
{
    /// <summary>
    /// Stands in for a human trooper while the player is the commander. It answers pings first, then builds
    /// what was ordered, deals with events, defends the chapel and repairs damaged towers — moving by walking
    /// and by the same recharging teleport a player has.
    /// </summary>
    public sealed class AITrooper : MonoBehaviour, ITrooperBody
    {
        private const float WalkSpeed = 2.2f;
        private const float DecisionInterval = 0.5f;
        private const float ArrivalDistance = 1.5f;
        private const float DefendRadius = 14f;
        private const float EyeHeight = 1.7f;

        private static readonly WeaponType[] Preference =
            { WeaponType.Crossbow, WeaponType.Bow, WeaponType.Flamethrower, WeaponType.Sword };

        private TrooperUnit unit;
        private Vector3 destination;
        private IHittable attackTarget;
        private PingSystem.Ping currentPing;
        private float decisionTimer;
        private float attackTimer;
        private Vector3 facing = Vector3.forward;

        public Vector3 FeetPosition => transform.position;
        public Vector3 HeadPosition => transform.position + Vector3.up * EyeHeight + facing * 0.2f;

        public static AITrooper Create(TrooperUnit unit)
        {
            var go = new GameObject("AI Trooper") { layer = Layers.Field };
            go.transform.position = FieldLayout.TrooperSpawn.position;
            var ai = go.AddComponent<AITrooper>();
            ai.unit = unit;
            ai.destination = FieldLayout.TrooperSpawn.position;
            unit.Initialize(ai);
            return ai;
        }

        public void Respawn(Vector3 position)
        {
            transform.position = position;
            destination = position;
            attackTarget = null;
        }

        public void OnDeath()
        {
            attackTarget = null;
        }

        private void Update()
        {
            if (!Game.IsRunning || unit.IsDead) return;
            float dt = Time.deltaTime;

            decisionTimer -= dt;
            if (decisionTimer <= 0f)
            {
                decisionTimer = DecisionInterval;
                Decide();
            }

            Move(dt);
            Fight(dt);
        }

        private static PingSystem Pings => Game.Pings;

        // ---- Decisions --------------------------------------------------------------------------

        private void Decide()
        {
            attackTarget = null;
            TryRearm();

            // 0. Badly hurt and under attack: fall back to the chapel door.
            if (unit.Health.Fraction < 0.3f && Game.Enemies.FindTarget(transform.position, 6f, TargetPriority.Closest) != null)
            {
                destination = FieldLayout.TrooperSpawn.position;
                return;
            }

            // 1. The commander's latest ping is an order.
            currentPing = Pings.Latest;
            if (currentPing != null)
            {
                if (FieldLayout.FlatDistance(transform.position, currentPing.Position) < ArrivalDistance + 1f)
                    Pings.Remove(currentPing);
                else
                {
                    destination = currentPing.Position;
                    attackTarget = NearestThreat(transform.position, Range);
                    return;
                }
            }

            // 2. Construction the commander has paid for.
            var order = Game.Towers.Sites.Where(s => s.AwaitsTrooper && !s.IsHeld)
                .OrderBy(s => FieldLayout.FlatDistance(s.Position, transform.position)).FirstOrDefault();
            if (order != null)
            {
                destination = Approach(order.Position, order.FootprintRadius + 1.2f);
                attackTarget = NearestThreat(transform.position, Range);
                return;
            }

            // 3. Events.
            var fieldEvent = Game.Events.Active.OrderBy(e => FieldLayout.FlatDistance(e.Position, transform.position)).FirstOrDefault();
            if (fieldEvent != null)
            {
                var hittable = FindEventTarget(fieldEvent);
                destination = fieldEvent.Kind == FieldEventKind.GoldChest ? fieldEvent.Position : Approach(fieldEvent.Position, StandOff);
                attackTarget = hittable ?? NearestThreat(transform.position, Range);
                return;
            }

            // 4. Defend the chapel.
            var threat = Game.Enemies.FindTarget(Vector3.zero, DefendRadius, TargetPriority.MostAdvanced)
                         ?? Game.Enemies.FindTarget(transform.position, 10f, TargetPriority.Closest);
            if (threat != null)
            {
                destination = Approach(threat.GroundPosition, StandOff);
                attackTarget = threat;
                return;
            }

            // 5. Repairs.
            var damaged = Game.Towers.Sites.Where(s => s.NeedsRepair).OrderBy(s => s.Health.Fraction).FirstOrDefault();
            if (damaged != null)
            {
                destination = Approach(damaged.Position, damaged.FootprintRadius + 1.2f);
                return;
            }

            destination = FieldLayout.TrooperSpawn.position;
        }

        private IHittable FindEventTarget(FieldEvent fieldEvent)
        {
            var targets = fieldEvent.GetComponentsInChildren<EventTarget>();
            return targets.Where(t => t.IsAlive).OrderBy(t => (t.HitCenter - transform.position).sqrMagnitude).FirstOrDefault();
        }

        private static IHittable NearestThreat(Vector3 position, float radius) =>
            Game.Enemies.FindTarget(position, radius, TargetPriority.Closest);

        private Vector3 Approach(Vector3 target, float standOff)
        {
            Vector3 away = FieldLayout.Flatten(transform.position - target);
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            return FieldLayout.Clamp(target + away.normalized * standOff, 0.5f);
        }

        // ---- Movement ---------------------------------------------------------------------------

        private void Move(float dt)
        {
            Vector3 position = transform.position;
            Vector3 toGoal = FieldLayout.Flatten(destination - position);
            float distance = toGoal.magnitude;
            if (distance < 0.2f) return;
            facing = toGoal / distance;

            if (distance > 4f && unit.TeleportReady)
            {
                float hop = Mathf.Min(Game.Balance.teleportRange, distance - 1f);
                Vector3 landing = Game.Towers.ResolveObstacles(position + facing * hop, 0.4f, null);
                if (FieldLayout.IsInside(landing, 0.5f) && unit.TryConsumeTeleport())
                {
                    transform.position = landing;
                    return;
                }
            }

            Vector3 next = position + facing * Mathf.Min(WalkSpeed * dt, distance);
            transform.position = Game.Towers.ResolveObstacles(next, 0.4f, null);
        }

        // ---- Combat -----------------------------------------------------------------------------

        private WeaponDefinition Weapon => Game.Database.Get(unit.Arsenal.Active);
        private float Range => Weapon.aiRange;
        private float StandOff => Mathf.Max(1.2f, Range * 0.7f);

        private void Fight(float dt)
        {
            if (attackTarget == null || !attackTarget.IsAlive)
            {
                attackTarget = null;
                return;
            }
            float distance = Vector3.Distance(attackTarget.HitCenter, transform.position + Vector3.up) - attackTarget.HitRadius;
            if (distance > Range) return;

            attackTimer -= dt;
            if (attackTimer > 0f) return;
            const float swingInterval = 0.8f;
            attackTimer = swingInterval;
            var weapon = Weapon;
            var type = weapon.type == WeaponType.Flamethrower ? DamageType.Fire : weapon.type == WeaponType.HolyWater ? DamageType.Holy : DamageType.Physical;
            attackTarget.TakeDamage(new DamageInfo(weapon.aiDamagePerSecond * swingInterval * unit.DamageMultiplier, type, DamageSource.Trooper, attackTarget.HitCenter));
        }

        /// <summary>Picks up a better weapon when passing the chapel's rack.</summary>
        private void TryRearm()
        {
            if (FieldLayout.FlatDistance(transform.position, Game.Towers.Core.RackPosition) > 4f) return;
            var arsenal = unit.Arsenal;
            foreach (var type in Preference)
            {
                if (type == arsenal.Active) return;
                if (arsenal.CanTake(type))
                {
                    arsenal.Take(type);
                    return;
                }
            }
        }
    }
}
