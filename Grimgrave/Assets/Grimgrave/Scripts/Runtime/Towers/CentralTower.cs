using System;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.World;
using UnityEngine;
using UnityEngine.AI;

namespace Grimgrave.Towers
{
    /// <summary>
    /// The chapel at the heart of the field. If it falls, the game is lost. It cannot be moved or repaired.
    /// </summary>
    public sealed class CentralTower : MonoBehaviour, IEnemyTarget
    {
        private const float AlarmInterval = 6f;

        public HealthPool Health { get; private set; }
        public EnemyTargetKind Kind => EnemyTargetKind.CentralTower;
        public Vector3 Position => transform.position;
        public float Radius => Game.Balance.coreRadius;
        public bool IsTargetable => !Health.IsDepleted;
        public bool IsAlive => !Health.IsDepleted;

        /// <summary>Where the trooper's weapon rack stands, just outside the chapel door.</summary>
        public Vector3 RackPosition => new Vector3(0f, 0f, Radius + 1.6f);

        public event Action Damaged;

        private float alarmCooldown;

        public void Initialize()
        {
            Health = new HealthPool(Game.Balance.coreHealth);
            var obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(Radius * 1.6f, 6f, Radius * 1.6f);
            obstacle.center = Vector3.up * 3f;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;

            if (Game.LocalRole == PlayerRole.Trooper)
                VisualFactory.CreateMesh("Chapel", ModelLibrary.CentralTower(), transform, null, Layers.Field);
        }

        public Vector3 GetAttackPoint(Vector3 attacker)
        {
            Vector3 away = FieldLayout.Flatten(attacker - Position);
            if (away.sqrMagnitude < 0.0001f) away = Vector3.forward;
            return Position + away.normalized * Radius;
        }

        public void TakeDamage(in DamageInfo damage)
        {
            if (!IsAlive || !Game.IsRunning) return;
            bool destroyed = Health.Damage(damage.Amount);
            Damaged?.Invoke();

            alarmCooldown -= Time.deltaTime;
            if (alarmCooldown <= 0f && Health.Fraction < 0.5f)
            {
                alarmCooldown = AlarmInterval;
                SoundPlayer.PlayGlobal(SoundId.Bell, 0.35f, 1.4f);
            }

            if (destroyed)
            {
                SoundPlayer.PlayField(SoundId.TowerCollapse, Position, 1f, 0.6f);
                Effects.Burst(EffectKind.Dust, Position, 6f);
                Effects.Burst(EffectKind.DeathSmoke, Position + Vector3.up * 5f, 6f);
                Game.Manager.TriggerGameOver();
            }
        }

        private void Update()
        {
            if (alarmCooldown > 0f) alarmCooldown -= Time.deltaTime;
        }
    }
}
