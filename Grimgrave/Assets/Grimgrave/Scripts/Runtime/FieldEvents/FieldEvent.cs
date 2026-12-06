using System;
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
        /// <summary>Identifies the event in online snapshots.</summary>
        public int NetId { get; internal set; }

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
}
