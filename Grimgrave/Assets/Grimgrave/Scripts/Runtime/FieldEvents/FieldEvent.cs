using System;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.FieldEvents
{
    public enum FieldEventKind
    {
        GoldChest,
        Tombstone,
        RatAttack,
        MoonstoneIdol
    }

    /// <summary>
    /// A side objective that appears on the field. The commander sees it on the map and steers the trooper
    /// to it; the trooper resolves it in person.
    /// </summary>
    public abstract class FieldEvent : MonoBehaviour
    {
        public abstract FieldEventKind Kind { get; }
        public abstract string Title { get; }
        /// <summary>Short instruction shown on the commander's map.</summary>
        public abstract string Objective { get; }
        public virtual float? TimeRemaining => null;

        public Vector3 Position => transform.position;
        public bool IsActive { get; private set; } = true;

        public event Action<FieldEvent> Ended;

        protected static bool ShowVisuals => Game.LocalRole == PlayerRole.Trooper;

        protected void End()
        {
            if (!IsActive) return;
            IsActive = false;
            OnEnded();
            Ended?.Invoke(this);
            Destroy(gameObject, 1.5f);
        }

        protected virtual void OnEnded() { }

        protected GameObject AddModel(Mesh mesh, Transform parent = null, Material material = null)
        {
            if (!ShowVisuals) return null;
            return VisualFactory.CreateMesh("Model", mesh, parent != null ? parent : transform, material, Layers.Field);
        }
    }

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
