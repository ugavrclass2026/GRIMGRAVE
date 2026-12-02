using System;
using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Enemies;
using UnityEngine;

namespace Grimgrave.Combat
{
    /// <summary>
    /// Geometry helpers and target lookups for everything the trooper can strike. Enemies are found through
    /// the <see cref="EnemyManager"/>; event objects (tombstones, idols, rats) register here directly.
    /// </summary>
    public static class CombatQueries
    {
        private static readonly List<IHittable> ExtraTargets = new List<IHittable>();
        private static readonly List<Enemy> EnemyBuffer = new List<Enemy>();

        public static void Register(IHittable target)
        {
            if (!ExtraTargets.Contains(target)) ExtraTargets.Add(target);
        }

        public static void Unregister(IHittable target) => ExtraTargets.Remove(target);

        public static void ClearRegistry() => ExtraTargets.Clear();

        /// <summary>Invokes <paramref name="action"/> for every live hittable whose body overlaps the sphere.</summary>
        public static void ForEachInSphere(Vector3 center, float radius, Action<IHittable> action)
        {
            EnemyBuffer.Clear();
            Game.Enemies.QueryRadius(center, radius + 2f, EnemyBuffer);
            foreach (var enemy in EnemyBuffer)
                if (enemy.IsAlive && (enemy.HitCenter - center).sqrMagnitude <= Sqr(radius + enemy.HitRadius))
                    action(enemy);

            for (int i = ExtraTargets.Count - 1; i >= 0; i--)
            {
                var target = ExtraTargets[i];
                if (target.IsAlive && (target.HitCenter - center).sqrMagnitude <= Sqr(radius + target.HitRadius))
                    action(target);
            }
        }

        /// <summary>Finds the first hittable a thick segment passes through.</summary>
        public static bool SweepFirst(Vector3 from, Vector3 to, float thickness, out IHittable hit, out Vector3 point,
            ICollection<IHittable> ignore = null, bool includeEventTargets = true)
        {
            hit = null;
            point = to;
            float best = float.MaxValue;
            Vector3 mid = (from + to) * 0.5f;
            float reach = (to - from).magnitude * 0.5f + thickness + 3f;

            EnemyBuffer.Clear();
            Game.Enemies.QueryRadius(mid, reach, EnemyBuffer);
            foreach (var enemy in EnemyBuffer)
                Consider(enemy, from, to, thickness, ignore, ref best, ref hit, ref point);
            if (includeEventTargets)
                foreach (var target in ExtraTargets)
                    Consider(target, from, to, thickness, ignore, ref best, ref hit, ref point);
            return hit != null;
        }

        private static void Consider(IHittable target, Vector3 from, Vector3 to, float thickness,
            ICollection<IHittable> ignore, ref float best, ref IHittable hit, ref Vector3 point)
        {
            if (!target.IsAlive || (ignore != null && ignore.Contains(target))) return;
            if (!SegmentSphere(from, to, target.HitCenter, target.HitRadius + thickness, out float t) || t >= best) return;
            best = t;
            hit = target;
            point = Vector3.Lerp(from, to, t);
        }

        /// <summary>Intersects segment a→b with a sphere, returning the entry fraction along the segment.</summary>
        public static bool SegmentSphere(Vector3 a, Vector3 b, Vector3 center, float radius, out float t)
        {
            Vector3 d = b - a;
            Vector3 f = a - center;
            float aa = Vector3.Dot(d, d);
            t = 0f;
            if (aa < 1e-8f) return f.sqrMagnitude <= radius * radius;
            float bb = 2f * Vector3.Dot(f, d);
            float cc = Vector3.Dot(f, f) - radius * radius;
            if (cc <= 0f) return true;
            float discriminant = bb * bb - 4f * aa * cc;
            if (discriminant < 0f) return false;
            t = (-bb - Mathf.Sqrt(discriminant)) / (2f * aa);
            return t >= 0f && t <= 1f;
        }

        /// <summary>Closest point to <paramref name="p"/> on segment a→b.</summary>
        public static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq < 1e-8f) return a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lengthSq);
            return a + ab * t;
        }

        private static float Sqr(float v) => v * v;
    }
}
