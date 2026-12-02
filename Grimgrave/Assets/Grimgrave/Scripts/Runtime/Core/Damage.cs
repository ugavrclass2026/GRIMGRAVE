using UnityEngine;

namespace Grimgrave.Core
{
    public enum DamageType
    {
        /// <summary>Reduced by armor.</summary>
        Physical,
        /// <summary>Ignores armor and ignites tar.</summary>
        Fire,
        /// <summary>Holy light. Reduced by armor.</summary>
        Holy,
        /// <summary>Ignores armor and every other modifier.</summary>
        True
    }

    public enum DamageSource
    {
        Tower,
        Trooper,
        Enemy,
        Event
    }

    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly DamageType Type;
        public readonly DamageSource Source;
        public readonly Vector3 Point;

        public DamageInfo(float amount, DamageType type, DamageSource source, Vector3 point)
        {
            Amount = amount;
            Type = type;
            Source = source;
            Point = point;
        }

        public DamageInfo WithAmount(float amount) => new DamageInfo(amount, Type, Source, Point);
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(in DamageInfo damage);
    }

    /// <summary>Something the trooper's weapons can strike (enemies and event objects).</summary>
    public interface IHittable : IDamageable
    {
        Vector3 HitCenter { get; }
        float HitRadius { get; }
    }

    public enum EnemyTargetKind
    {
        CentralTower,
        Tower,
        Wall,
        Trooper
    }

    /// <summary>Something enemies can attack.</summary>
    public interface IEnemyTarget : IDamageable
    {
        EnemyTargetKind Kind { get; }
        Vector3 Position { get; }
        float Radius { get; }
        /// <summary>False while the target cannot currently be attacked (lifted towers, dead trooper).</summary>
        bool IsTargetable { get; }
        /// <summary>The nearest point on the target's surface for an attacker standing at <paramref name="attacker"/>.</summary>
        Vector3 GetAttackPoint(Vector3 attacker);
    }
}
