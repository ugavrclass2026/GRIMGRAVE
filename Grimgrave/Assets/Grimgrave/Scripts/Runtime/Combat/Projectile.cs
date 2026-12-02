using System;
using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Enemies;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Combat
{
    public readonly struct ProjectileImpact
    {
        /// <summary>The struck target, or null when the projectile hit the ground or lost its target.</summary>
        public readonly IHittable Target;
        public readonly Vector3 Point;

        public ProjectileImpact(IHittable target, Vector3 point)
        {
            Target = target;
            Point = point;
        }
    }

    /// <summary>
    /// A pooled projectile. Towers fire homing, lobbed or piercing shots; the trooper throws ballistic ones
    /// that collide with any hittable or the ground.
    /// </summary>
    public sealed class Projectile : MonoBehaviour
    {
        private enum Mode
        {
            Homing,
            Lob,
            Ballistic,
            Piercing
        }

        private const float Gravity = 9.81f;
        private const float MaxLifetime = 8f;

        private static readonly Stack<Projectile> Pool = new Stack<Projectile>();
        private static Transform poolRoot;

        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private Mode mode;
        private Action<ProjectileImpact> onImpact;
        private float age;

        private Enemy homingTarget;
        private Vector3 lastTargetPosition;
        private float speed;

        private Vector3 lobStart;
        private Vector3 lobEnd;
        private float lobDuration;
        private float lobHeight;

        private Vector3 velocity;
        private float gravityScale;
        private float thickness;
        private float spin;

        private int pierceRemaining;
        private float rangeRemaining;
        private readonly HashSet<IHittable> alreadyHit = new HashSet<IHittable>();

        // ---- Launchers --------------------------------------------------------------------------

        /// <summary>Flies straight at an enemy and always arrives (at its last position if it dies).</summary>
        public static void Homing(Mesh mesh, Vector3 from, Enemy target, float speed, Action<ProjectileImpact> onImpact)
        {
            var p = Rent(mesh, from, onImpact, Mode.Homing);
            p.homingTarget = target;
            p.lastTargetPosition = target.HitCenter;
            p.speed = speed;
        }

        /// <summary>Arcs to a fixed point over a set flight time.</summary>
        public static void Lob(Mesh mesh, Vector3 from, Vector3 to, float duration, float arcHeight, Action<ProjectileImpact> onImpact)
        {
            var p = Rent(mesh, from, onImpact, Mode.Lob);
            p.lobStart = from;
            p.lobEnd = to;
            p.lobDuration = Mathf.Max(0.1f, duration);
            p.lobHeight = arcHeight;
            p.spin = 360f;
        }

        /// <summary>A physical throw or shot that stops at the first hittable or the ground.</summary>
        public static void Ballistic(Mesh mesh, Vector3 from, Vector3 velocity, float gravityScale, float thickness,
            float spin, Action<ProjectileImpact> onImpact)
        {
            var p = Rent(mesh, from, onImpact, Mode.Ballistic);
            p.velocity = velocity;
            p.gravityScale = gravityScale;
            p.thickness = thickness;
            p.spin = spin;
            p.transform.rotation = Quaternion.LookRotation(velocity.sqrMagnitude > 0.01f ? velocity : Vector3.forward);
        }

        /// <summary>A straight shot that passes through up to <paramref name="maxTargets"/> targets.</summary>
        public static void Piercing(Mesh mesh, Vector3 from, Vector3 direction, float speed, float range, int maxTargets,
            float thickness, Action<ProjectileImpact> onImpact)
        {
            var p = Rent(mesh, from, onImpact, Mode.Piercing);
            p.velocity = direction.normalized * speed;
            p.rangeRemaining = range;
            p.pierceRemaining = maxTargets;
            p.thickness = thickness;
            p.transform.rotation = Quaternion.LookRotation(direction);
        }

        private static Projectile Rent(Mesh mesh, Vector3 position, Action<ProjectileImpact> onImpact, Mode mode)
        {
            if (poolRoot == null) poolRoot = new GameObject("Projectiles").transform;

            Projectile p = null;
            while (Pool.Count > 0 && p == null) p = Pool.Pop();
            if (p == null)
            {
                var go = new GameObject("Projectile") { layer = Layers.Field };
                go.transform.SetParent(poolRoot, false);
                p = go.AddComponent<Projectile>();
                p.meshFilter = go.AddComponent<MeshFilter>();
                p.meshRenderer = go.AddComponent<MeshRenderer>();
                p.meshRenderer.sharedMaterial = VisualFactory.Assets.lit;
                p.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Projectiles are only drawn where someone can see the field.
            bool visible = mesh != null && Game.LocalRole == PlayerRole.Trooper;
            p.meshFilter.sharedMesh = mesh;
            p.meshRenderer.enabled = visible;
            p.transform.position = position;
            p.mode = mode;
            p.onImpact = onImpact;
            p.age = 0f;
            p.spin = 0f;
            p.alreadyHit.Clear();
            p.gameObject.SetActive(true);
            return p;
        }

        private void Release()
        {
            onImpact = null;
            homingTarget = null;
            gameObject.SetActive(false);
            Pool.Push(this);
        }

        private void Impact(IHittable target, Vector3 point)
        {
            onImpact?.Invoke(new ProjectileImpact(target, point));
        }

        // ---- Simulation -------------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (age > MaxLifetime)
            {
                Release();
                return;
            }

            switch (mode)
            {
                case Mode.Homing: UpdateHoming(dt); break;
                case Mode.Lob: UpdateLob(); break;
                case Mode.Ballistic: UpdateBallistic(dt); break;
                default: UpdatePiercing(dt); break;
            }
        }

        private void UpdateHoming(float dt)
        {
            bool targetAlive = homingTarget != null && homingTarget.IsAlive;
            if (targetAlive) lastTargetPosition = homingTarget.HitCenter;

            Vector3 toTarget = lastTargetPosition - transform.position;
            float step = speed * dt;
            if (toTarget.magnitude <= step + 0.2f)
            {
                Impact(targetAlive ? homingTarget : null, lastTargetPosition);
                Release();
                return;
            }
            transform.rotation = Quaternion.LookRotation(toTarget);
            transform.position += toTarget.normalized * step;
        }

        private void UpdateLob()
        {
            float t = Mathf.Clamp01(age / lobDuration);
            Vector3 position = Vector3.Lerp(lobStart, lobEnd, t) + Vector3.up * (4f * lobHeight * t * (1f - t));
            transform.position = position;
            transform.Rotate(spin * Time.deltaTime, spin * 0.6f * Time.deltaTime, 0f, Space.Self);
            if (t >= 1f)
            {
                Impact(null, lobEnd);
                Release();
            }
        }

        private void UpdateBallistic(float dt)
        {
            Vector3 from = transform.position;
            velocity += Vector3.down * Gravity * gravityScale * dt;
            Vector3 to = from + velocity * dt;

            if (CombatQueries.SweepFirst(from, to, thickness, out var hit, out var point))
            {
                transform.position = point;
                Impact(hit, point);
                Release();
                return;
            }

            if (to.y <= 0.02f)
            {
                float t = from.y / Mathf.Max(0.0001f, from.y - to.y);
                Vector3 ground = Vector3.Lerp(from, to, Mathf.Clamp01(t));
                ground.y = 0.02f;
                Impact(null, ground);
                Release();
                return;
            }

            transform.position = to;
            if (spin > 0f) transform.Rotate(spin * dt, spin * 0.7f * dt, 0f, Space.Self);
            else if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
        }

        private void UpdatePiercing(float dt)
        {
            Vector3 from = transform.position;
            float step = velocity.magnitude * dt;
            Vector3 to = from + velocity * dt;

            while (pierceRemaining > 0 && CombatQueries.SweepFirst(from, to, thickness, out var hit, out var point, alreadyHit, false))
            {
                alreadyHit.Add(hit);
                pierceRemaining--;
                Impact(hit, point);
            }

            rangeRemaining -= step;
            transform.position = to;
            if (pierceRemaining <= 0 || rangeRemaining <= 0f || to.y <= 0f)
                Release();
        }

        /// <summary>Clears pooled projectiles when a scene unloads.</summary>
        public static void ResetPool()
        {
            Pool.Clear();
            poolRoot = null;
        }
    }
}
