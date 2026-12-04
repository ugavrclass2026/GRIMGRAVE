using System;
using UnityEngine;

namespace Grimgrave.Core
{
    /// <summary>
    /// Plain health counter shared by every damageable entity.
    /// </summary>
    [Serializable]
    public sealed class HealthPool
    {
        public float Max { get; private set; }
        public float Current { get; private set; }

        public bool IsDepleted => Current <= 0f;
        public bool IsFull => Current >= Max;
        public float Fraction => Max > 0f ? Current / Max : 0f;

        public event Action Changed;

        public HealthPool(float max)
        {
            Reset(max);
        }

        public void Reset(float max)
        {
            Max = max;
            Current = max;
            Changed?.Invoke();
        }

        /// <summary>Online Commander only: copies the host's numbers.</summary>
        public void SetFromNetwork(float max, float current)
        {
            if (Mathf.Approximately(Max, max) && Mathf.Approximately(Current, current)) return;
            Max = max;
            Current = Mathf.Clamp(current, 0f, max);
            Changed?.Invoke();
        }

        /// <returns>True when this damage depleted the pool.</returns>
        public bool Damage(float amount)
        {
            if (IsDepleted || amount <= 0f) return false;
            Current = Mathf.Max(0f, Current - amount);
            Changed?.Invoke();
            return IsDepleted;
        }

        public void Heal(float amount)
        {
            if (IsDepleted || amount <= 0f || IsFull) return;
            Current = Mathf.Min(Max, Current + amount);
            Changed?.Invoke();
        }
    }
}
