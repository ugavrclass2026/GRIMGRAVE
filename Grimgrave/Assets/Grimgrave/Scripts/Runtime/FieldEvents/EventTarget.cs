using System;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.FieldEvents
{
    /// <summary>A destructible body belonging to an event (tombstone, idol, rat).</summary>
    public sealed class EventTarget : MonoBehaviour, IHittable
    {
        private Vector3 centerOffset;
        private HitFlash flash;

        public HealthPool Health { get; private set; }
        public float HitRadius { get; private set; }
        public Vector3 HitCenter => transform.position + centerOffset;
        public bool IsAlive => Health != null && !Health.IsDepleted;

        public event Action<EventTarget> Destroyed;

        public void Initialize(float health, float radius, Vector3 offset)
        {
            Health = new HealthPool(health);
            HitRadius = radius;
            centerOffset = offset;
            if (Game.LocalRole == PlayerRole.Trooper) flash = gameObject.AddComponent<HitFlash>();
            CombatQueries.Register(this);
        }

        public void TakeDamage(in DamageInfo damage)
        {
            if (!IsAlive) return;
            if (flash != null) flash.Flash();
            if (Health.Damage(damage.Amount))
            {
                CombatQueries.Unregister(this);
                Destroyed?.Invoke(this);
            }
        }

        private void OnDestroy() => CombatQueries.Unregister(this);
    }
}
