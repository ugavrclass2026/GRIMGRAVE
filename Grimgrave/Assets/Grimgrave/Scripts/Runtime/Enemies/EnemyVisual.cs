using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Enemies
{
    /// <summary>
    /// Assembles an enemy's articulated model and animates it procedurally: walk cycles, hovering, wing beats,
    /// attack lunges, a tar tint and a sinking death.
    /// </summary>
    public sealed class EnemyVisual : MonoBehaviour
    {
        private struct AnimatedPart
        {
            public Transform Transform;
            public PartRole Role;
            public Quaternion Rest;
            public Vector3 RestPosition;
        }

        private readonly List<AnimatedPart> parts = new List<AnimatedPart>();
        private Enemy enemy;
        private Transform rig;
        private HitFlash flash;
        private float phase;
        private float deathTime = -1f;
        private ParticleSystem tarDrip;
        private ParticleSystem burnFlames;

        public void Build(Enemy owner)
        {
            enemy = owner;
            rig = VisualFactory.CreateEmpty("Rig", transform, Layers.Field).transform;
            var model = ModelLibrary.Enemy(owner.Definition.type);

            Transform body = null;
            Vector3 bodyPivot = Vector3.zero;
            foreach (var part in model.Parts)
            {
                if (part.Role != PartRole.Body) continue;
                body = Spawn(part, rig, part.Pivot);
                bodyPivot = part.Pivot;
            }
            foreach (var part in model.Parts)
            {
                if (part.Role == PartRole.Body) continue;
                bool onBody = part.AttachesToBody && body != null;
                Spawn(part, onBody ? body : rig, onBody ? part.Pivot - bodyPivot : part.Pivot);
            }

            flash = gameObject.AddComponent<HitFlash>();
            owner.Damaged += _ => flash.Flash();
            owner.Died += _ => deathTime = 0f;
            phase = Random.value * 10f;

            tarDrip = Effects.CreateAttached(EffectKind.TarDrip, transform, Vector3.up * owner.Definition.bodyHeight * 0.6f);
            burnFlames = Effects.CreateAttached(EffectKind.BurnFlames, transform, Vector3.up * owner.Definition.bodyHeight * 0.5f);
        }

        private Transform Spawn(ModelPart part, Transform parent, Vector3 localPosition)
        {
            var go = VisualFactory.CreateMesh(part.Role.ToString(), part.Mesh, parent, null, Layers.Field);
            go.transform.localPosition = localPosition;
            parts.Add(new AnimatedPart { Transform = go.transform, Role = part.Role, Rest = Quaternion.identity, RestPosition = localPosition });
            return go.transform;
        }

        private void LateUpdate()
        {
            if (enemy == null) return;
            float dt = Time.deltaTime;

            if (deathTime >= 0f)
            {
                AnimateDeath(dt);
                return;
            }

            UpdateStatusEffects();

            float speed = enemy.Velocity.magnitude;
            float stride = enemy.Definition.type == EnemyType.Spider ? 9f : 3.2f / Mathf.Max(0.6f, enemy.Definition.bodyHeight * 0.55f);
            phase += dt * (speed > 0.05f ? speed * stride : 1.2f);
            float swing = Mathf.Sin(phase);
            float moving = Mathf.Clamp01(speed / Mathf.Max(0.1f, enemy.Definition.speed));
            float lunge = enemy.IsAttacking ? Mathf.Sin(enemy.AttackAnimation / 0.45f * Mathf.PI) : 0f;

            foreach (var part in parts)
                part.Transform.localRotation = part.Rest * PoseFor(part.Role, swing, moving, lunge);

            if (enemy.IsFlying)
                rig.localPosition = Vector3.up * (Mathf.Sin(Time.time * 2.3f + phase * 0.1f) * 0.15f);
            else
                rig.localPosition = Vector3.up * (Mathf.Abs(Mathf.Cos(phase)) * 0.05f * moving);
        }

        private Quaternion PoseFor(PartRole role, float swing, float moving, float lunge)
        {
            float legAngle = swing * 32f * moving;
            switch (role)
            {
                case PartRole.LegLeft: return Quaternion.Euler(legAngle, 0, 0);
                case PartRole.LegRight: return Quaternion.Euler(-legAngle, 0, 0);
                case PartRole.ArmLeft: return Quaternion.Euler(-legAngle * 0.5f - lunge * 55f, 0, 0);
                case PartRole.ArmRight: return Quaternion.Euler(legAngle * 0.5f - lunge * 70f, 0, 0);
                case PartRole.Body: return Quaternion.Euler(lunge * 12f, swing * 4f * moving, swing * 3f);
                case PartRole.Head: return Quaternion.Euler(Mathf.Sin(Time.time * 1.7f + phase) * 6f, Mathf.Sin(Time.time * 0.9f) * 14f, 0);
                case PartRole.WingLeft: return Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 9f) * 35f);
                case PartRole.WingRight: return Quaternion.Euler(0, 0, -Mathf.Sin(Time.time * 9f) * 35f);
                case PartRole.LegsA: return Quaternion.Euler(swing * 18f, swing * 14f * moving, 0);
                case PartRole.LegsB: return Quaternion.Euler(-swing * 18f, -swing * 14f * moving, 0);
                default: return Quaternion.identity;
            }
        }

        private void UpdateStatusEffects()
        {
            SetEmitting(tarDrip, enemy.IsTarred);
            SetEmitting(burnFlames, enemy.IsBurning);
        }

        private static void SetEmitting(ParticleSystem system, bool emitting)
        {
            if (system == null) return;
            if (emitting && !system.isEmitting) system.Play();
            else if (!emitting && system.isEmitting) system.Stop();
        }

        private void AnimateDeath(float dt)
        {
            deathTime += dt;
            SetEmitting(tarDrip, false);
            SetEmitting(burnFlames, false);
            float t = deathTime / 1.3f;
            rig.localRotation = Quaternion.Euler(Mathf.Min(1f, t * 3f) * -80f, 0, 0);
            rig.localPosition = Vector3.down * Mathf.Max(0f, t - 0.35f) * enemy.Definition.bodyHeight * 1.2f;
        }
    }
}
