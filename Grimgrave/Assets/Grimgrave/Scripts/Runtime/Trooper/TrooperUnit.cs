using System;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.Trooper
{
    /// <summary>
    /// The physical presence that moves the trooper around: the player's VR rig or the AI companion.
    /// </summary>
    public interface ITrooperBody
    {
        Vector3 FeetPosition { get; }
        Vector3 HeadPosition { get; }
        void Respawn(Vector3 position);
        void OnDeath();
    }

    /// <summary>
    /// Shared trooper state used by both the player and the AI: health, death and respawn, teleport charge,
    /// carried weapons, buffs, and the construction work their presence performs.
    /// </summary>
    public sealed class TrooperUnit : MonoBehaviour, IEnemyTarget
    {
        private const float BodyRadius = 0.35f;

        public HealthPool Health { get; private set; }
        public TrooperArsenal Arsenal { get; private set; }
        public ITrooperBody Body { get; private set; }

        public bool IsDead { get; private set; }
        public float RespawnRemaining { get; private set; }
        /// <summary>0 right after a teleport, 1 when ready again.</summary>
        public float TeleportCharge { get; private set; } = 1f;
        public bool TeleportReady => TeleportCharge >= 1f && !IsDead;
        public bool IsSoothed => soothingRemaining > 0f;
        public float DamageMultiplier => Game.Towers.TrooperDamageMultiplier;

        public EnemyTargetKind Kind => EnemyTargetKind.Trooper;
        public Vector3 Position => FieldLayout.Flatten(Body.FeetPosition);
        public float Radius => BodyRadius;
        public bool IsTargetable => !IsDead;
        public bool IsAlive => !IsDead;

        public event Action<float> Damaged;
        public event Action Died;
        public event Action Respawned;

        private float soothingRemaining;

        public void Initialize(ITrooperBody body)
        {
            Body = body;
            Health = new HealthPool(Game.Balance.trooperHealth);
            Arsenal = new TrooperArsenal();
        }

        public Vector3 GetAttackPoint(Vector3 attacker) => Position;

        /// <summary>Online Commander only: copies the host's trooper.</summary>
        public void ApplyNetworkState(bool dead, float respawnRemaining, float health, WeaponType weapon)
        {
            IsDead = dead;
            RespawnRemaining = respawnRemaining;
            Health.SetFromNetwork(Game.Balance.trooperHealth, health);
            Arsenal.SetFromNetwork(weapon);
        }

        private void Update()
        {
            if (!Game.IsRunning) return;
            float dt = Time.deltaTime;
            if (Net.NetSession.IsReplica)
            {
                if (IsDead) RespawnRemaining = Mathf.Max(0f, RespawnRemaining - dt);
                return;
            }
            Arsenal.Tick(dt);

            if (IsDead)
            {
                RespawnRemaining -= dt;
                if (RespawnRemaining <= 0f) Respawn();
                return;
            }

            if (soothingRemaining > 0f)
            {
                soothingRemaining -= dt;
                Health.Heal(Game.Balance.soothingHealPerSecond * dt);
            }

            if (TeleportCharge < 1f)
            {
                float rate = (IsSoothed ? Game.Balance.soothingTeleportRechargeMultiplier : 1f) / Game.Balance.teleportCooldown;
                TeleportCharge = Mathf.Min(1f, TeleportCharge + rate * dt);
            }

            Game.Towers.ApplyTrooperPresence(Position, dt);
        }

        public bool TryConsumeTeleport()
        {
            if (!TeleportReady) return false;
            TeleportCharge = 0f;
            return true;
        }

        public void RefillTeleport() => TeleportCharge = 1f;

        public void ApplySoothing(float duration) => soothingRemaining = Mathf.Max(soothingRemaining, duration);

        public void Heal(float amount) => Health.Heal(amount);

        public void TakeDamage(in DamageInfo damage)
        {
            if (IsDead || !Game.IsRunning) return;
            Damaged?.Invoke(damage.Amount);
            if (Health.Damage(damage.Amount)) Die();
            else SoundPlayer.PlayAt(SoundId.PlayerHurt, Body.HeadPosition, 0.6f);
        }

        private void Die()
        {
            IsDead = true;
            RespawnRemaining = Game.Balance.respawnTime;
            SoundPlayer.PlayAt(SoundId.PlayerDeath, Body.HeadPosition, 1f);
            Body.OnDeath();
            Died?.Invoke();
        }

        private void Respawn()
        {
            IsDead = false;
            Health.Reset(Game.Balance.trooperHealth);
            TeleportCharge = 1f;
            Body.Respawn(FieldLayout.TrooperSpawn.position);
            SoundPlayer.PlayAt(SoundId.Respawn, FieldLayout.TrooperSpawn.position + Vector3.up * 1.5f, 0.8f);
            Respawned?.Invoke();
        }
    }
}
