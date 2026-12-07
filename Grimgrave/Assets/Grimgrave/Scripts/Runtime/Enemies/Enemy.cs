using System;
using System.Collections.Generic;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Towers;
using Grimgrave.World;
using UnityEngine;
using UnityEngine.AI;

namespace Grimgrave.Enemies
{
    /// <summary>
    /// A single monster: health, armor and status effects, steering toward whatever its brain picks, and
    /// melee attacks once in reach.
    /// </summary>
    public sealed class Enemy : MonoBehaviour, IHittable
    {
        private const float ThinkInterval = 0.25f;
        private const float RepathInterval = 1.5f;
        private const float DeathDuration = 1.4f;

        public EnemyDefinition Definition { get; private set; }
        public HealthPool Health { get; private set; }
        public bool IsAlive => Health != null && !Health.IsDepleted;
        public bool IsFlying => Definition.flying;
        public bool IsTarred => tarRemaining > 0f;
        public bool IsAttacking => attackAnimation > 0f;
        public float AttackAnimation => attackAnimation;
        public Vector3 Velocity { get; private set; }
        public IEnemyTarget CurrentTarget { get; private set; }

        public Vector3 GroundPosition => FieldLayout.Flatten(transform.position);
        public Vector3 HitCenter => transform.position + Vector3.up * (Definition.bodyHeight * 0.55f);
        public float HitRadius => Definition.bodyRadius * 1.3f;
        public float EffectiveArmor => Definition.armor * armorMultiplier;
        public float DistanceToCore => FieldLayout.FlatDistance(transform.position, Vector3.zero);

        public event Action<Enemy> Died;
        public event Action<Enemy> Damaged;

        /// <summary>Identifies the enemy in online snapshots.</summary>
        public int NetId { get; internal set; }
        /// <summary>Online Commander only: a puppet moved by the host's snapshots, with no brain.</summary>
        public bool IsReplica { get; private set; }
        private Vector3 replicaTarget;
        private Quaternion replicaRotation;

        private EnemyBrain brain;
        private float thinkTimer;
        private float attackCooldown;
        private float attackAnimation;
        private float altitude;

        private float tarRemaining;
        private float tarSlow;
        private float burnRemaining;
        private float burnDamagePerSecond;
        private float burnTick;
        private float armorMultiplier = 1f;
        private float armorReductionRemaining;

        private WallSegment blockingWall;
        private NavMeshPath path;
        private readonly List<Vector3> corners = new List<Vector3>();
        private int cornerIndex;
        private float repathTimer;
        private bool pathBlocked;

        public void Initialize(EnemyDefinition definition, float healthScale)
        {
            Definition = definition;
            Health = new HealthPool(definition.health * healthScale);
            brain = EnemyBrain.Create(this);
            altitude = definition.hoverHeight;
            thinkTimer = UnityEngine.Random.value * ThinkInterval;
            attackCooldown = definition.attackInterval * UnityEngine.Random.Range(0.3f, 1f);
            if (brain.UsesPathfinding) path = new NavMeshPath();
        }

        /// <summary>Online Commander only: sets up a puppet that follows the host instead of thinking.</summary>
        public void InitializeReplica(EnemyDefinition definition, int netId)
        {
            Definition = definition;
            NetId = netId;
            IsReplica = true;
            Health = new HealthPool(1f);
            replicaTarget = transform.position;
            replicaRotation = transform.rotation;
        }

        /// <summary>Online Commander only: the latest position, facing and health from the host.</summary>
        public void ApplyNetworkState(Vector3 position, float yaw, float healthFraction)
        {
            replicaTarget = position;
            replicaRotation = Quaternion.Euler(0f, yaw, 0f);
            // The host does the damage; a drop in health is how this side learns the enemy was hit (map flashes).
            bool hit = healthFraction < Health.Fraction - 0.002f;
            Health.SetFromNetwork(1f, Mathf.Max(0.001f, healthFraction));
            if (hit) Damaged?.Invoke(this);
        }

        /// <summary>Online Commander only: the host reported this enemy dead.</summary>
        public void ReplicaDie()
        {
            if (!IsAlive) return;
            Health.SetFromNetwork(1f, 0f);
            Die();
        }

        private void Update()
        {
            if (!IsAlive || !Game.IsRunning) return;
            float dt = Time.deltaTime;

            if (IsReplica)
            {
                // Glide toward the last reported position, so 10 updates a second still look smooth.
                Vector3 before = transform.position;
                transform.position = Vector3.Lerp(transform.position, replicaTarget, 1f - Mathf.Exp(-12f * dt));
                transform.rotation = Quaternion.Slerp(transform.rotation, replicaRotation, 1f - Mathf.Exp(-12f * dt));
                Velocity = (transform.position - before) / Mathf.Max(dt, 0.0001f);
                return;
            }

            TickStatuses(dt);
            if (!IsAlive) return;

            thinkTimer -= dt;
            if (thinkTimer <= 0f)
            {
                thinkTimer = ThinkInterval;
                CurrentTarget = ResolveTarget();
            }

            attackCooldown -= dt;
            attackAnimation = Mathf.Max(0f, attackAnimation - dt);

            if (CurrentTarget == null || !CurrentTarget.IsTargetable)
            {
                Velocity = Vector3.zero;
                return;
            }

            Vector3 attackPoint = CurrentTarget.GetAttackPoint(GroundPosition);
            float reach = Definition.attackRange + Definition.bodyRadius;
            if (FieldLayout.FlatDistance(GroundPosition, attackPoint) <= reach)
            {
                Velocity = Vector3.zero;
                Face(attackPoint, dt);
                if (attackCooldown <= 0f) Attack(attackPoint);
            }
            else
            {
                Move(attackPoint, dt);
            }

            UpdateAltitude(dt);
        }

        private IEnemyTarget ResolveTarget()
        {
            if (blockingWall != null && blockingWall.IsTargetable) return blockingWall;
            blockingWall = null;

            var target = brain.ChooseTarget();
            if (!brain.UsesPathfinding || target == null) return target;

            repathTimer -= ThinkInterval;
            if (repathTimer <= 0f)
            {
                repathTimer = RepathInterval;
                RecalculatePath(target.GetAttackPoint(GroundPosition));
            }
            if (pathBlocked)
            {
                // Completely walled in: the decision is to break through the nearest wall.
                var wall = Game.Towers.Walls.Nearest(GroundPosition);
                if (wall != null) return wall;
            }
            return target;
        }

        private void RecalculatePath(Vector3 destination)
        {
            corners.Clear();
            cornerIndex = 0;
            pathBlocked = false;
            if (!NavMesh.SamplePosition(GroundPosition, out var start, 3f, NavMesh.AllAreas)) return;
            if (!NavMesh.SamplePosition(destination, out var end, 6f, NavMesh.AllAreas)) return;
            NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path);
            pathBlocked = path.status != NavMeshPathStatus.PathComplete && Game.Towers.Walls.Segments.Count > 0;
            corners.AddRange(path.corners);
            cornerIndex = corners.Count > 1 ? 1 : 0;
        }

        // ---- Movement ---------------------------------------------------------------------------

        private void Move(Vector3 destination, float dt)
        {
            Vector3 goal = destination;
            if (brain.UsesPathfinding && corners.Count > 0 && !pathBlocked)
            {
                while (cornerIndex < corners.Count - 1 && FieldLayout.FlatDistance(GroundPosition, corners[cornerIndex]) < 0.8f)
                    cornerIndex++;
                goal = corners[Mathf.Min(cornerIndex, corners.Count - 1)];
                if (cornerIndex >= corners.Count - 1) goal = destination;
            }

            Vector3 position = GroundPosition;
            Vector3 toGoal = FieldLayout.Flatten(goal - position);
            float distance = toGoal.magnitude;
            if (distance < 0.001f) return;

            float speed = Definition.speed * (IsTarred ? 1f - tarSlow : 1f);
            Vector3 direction = toGoal / distance;
            Vector3 step = direction * Mathf.Min(speed * dt, distance);
            step += Game.Enemies.Separation(this) * dt;
            Vector3 next = position + step;

            if (!IsFlying)
            {
                next = Game.Towers.ResolveObstacles(next, Definition.bodyRadius, CurrentTarget);
                var wall = Game.Towers.Walls.FindBlocking(position, next, Definition.bodyRadius);
                if (wall != null && !ReferenceEquals(wall, CurrentTarget))
                {
                    blockingWall = wall;
                    CurrentTarget = wall;
                    Velocity = Vector3.zero;
                    return;
                }
            }

            Velocity = (next - position) / Mathf.Max(dt, 0.0001f);
            transform.position = new Vector3(next.x, transform.position.y, next.z);
            Face(next + direction, dt);
        }

        private void Face(Vector3 point, float dt)
        {
            Vector3 look = FieldLayout.Flatten(point - transform.position);
            if (look.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 360f * dt);
        }

        private void UpdateAltitude(float dt)
        {
            if (!IsFlying) return;
            float desired = Definition.hoverHeight;
            if (attackAnimation > 0f && Definition.hoverHeight > 2f) desired = 1.2f;
            altitude = Mathf.MoveTowards(altitude, desired, 3f * dt);
            transform.position = new Vector3(transform.position.x, altitude, transform.position.z);
        }

        // ---- Combat -----------------------------------------------------------------------------

        private void Attack(Vector3 point)
        {
            attackCooldown = Definition.attackInterval;
            attackAnimation = 0.45f;
            CurrentTarget.TakeDamage(new DamageInfo(Definition.damage, DamageType.Physical, DamageSource.Enemy, point));
            SoundPlayer.PlayField(SoundId.EnemyAttack, point, 0.5f);
        }

        public void TakeDamage(in DamageInfo damage)
        {
            if (!IsAlive || IsReplica) return;

            float amount = damage.Amount;
            if (damage.Type == DamageType.Fire && IsTarred)
            {
                amount *= 3f;
                tarRemaining = 0f;
                SoundPlayer.PlayField(SoundId.TarIgnite, HitCenter, 0.8f);
                Visuals.Effects.Burst(Visuals.EffectKind.FireBurst, HitCenter);
            }
            if (damage.Type == DamageType.Physical || damage.Type == DamageType.Holy)
                amount *= 1f - EffectiveArmor;

            Damaged?.Invoke(this);
            if (Health.Damage(amount)) Die();
        }

        /// <summary>Kills outright regardless of health or armor (the executor's finisher stake).</summary>
        public void Execute(Vector3 point) =>
            TakeDamage(new DamageInfo(Health.Current + 1f, DamageType.True, DamageSource.Tower, point));

        public void ApplyTar(float slow, float duration)
        {
            if (IsFlying || !IsAlive) return;
            tarRemaining = Mathf.Max(tarRemaining, duration);
            tarSlow = Mathf.Max(IsTarred ? tarSlow : 0f, slow);
        }

        public void ApplyBurn(float damagePerSecond, float duration)
        {
            burnDamagePerSecond = Mathf.Max(burnDamagePerSecond, damagePerSecond);
            burnRemaining = Mathf.Max(burnRemaining, duration);
        }

        public void ApplyArmorReduction(float multiplier, float duration)
        {
            armorMultiplier = Mathf.Min(armorMultiplier, multiplier);
            armorReductionRemaining = Mathf.Max(armorReductionRemaining, duration);
        }

        private void TickStatuses(float dt)
        {
            if (tarRemaining > 0f) tarRemaining -= dt;

            if (armorReductionRemaining > 0f)
            {
                armorReductionRemaining -= dt;
                if (armorReductionRemaining <= 0f) armorMultiplier = 1f;
            }

            if (burnRemaining > 0f)
            {
                burnRemaining -= dt;
                burnTick += dt;
                if (burnTick >= 0.5f)
                {
                    burnTick = 0f;
                    TakeDamage(new DamageInfo(burnDamagePerSecond * 0.5f, DamageType.Fire, DamageSource.Tower, HitCenter));
                }
                if (burnRemaining <= 0f) burnDamagePerSecond = 0f;
            }
        }

        public bool IsBurning => burnRemaining > 0f;

        private void Die()
        {
            Velocity = Vector3.zero;
            Died?.Invoke(this);
            SoundPlayer.PlayField(SoundId.EnemyDeath, HitCenter, 0.7f, Definition.type == EnemyType.GigaShambler ? 0.6f : 1f);
            Visuals.Effects.Burst(Visuals.EffectKind.DeathSmoke, HitCenter);
            Destroy(gameObject, DeathDuration);
        }
    }
}
