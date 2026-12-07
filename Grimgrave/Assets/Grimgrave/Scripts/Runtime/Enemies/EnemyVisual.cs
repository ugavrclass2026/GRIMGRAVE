using System.Collections.Generic;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Enemies
{
    /// <summary>
    /// Assembles an enemy's articulated model and animates it procedurally. Every enemy gets its own gait
    /// (stride, limp, droop, rhythm) and parts follow their targets with springy lag, so a crowd never moves in
    /// lockstep: shamblers lurch and loll, wraiths drift and bank, gargoyles beat their wings and glide.
    /// </summary>
    public sealed class EnemyVisual : MonoBehaviour
    {
        private const float DeathDuration = 1.3f;

        private sealed class AnimatedPart
        {
            public Transform Transform;
            public PartRole Role;
            public Vector3 RestPosition;
            public Quaternion Current = Quaternion.identity;
            /// <summary>-1 for left-hand parts, +1 for right, 0 for centre.</summary>
            public float Side;
        }

        /// <summary>Per-enemy variation so no two move alike.</summary>
        private struct Gait
        {
            public float Seed;
            public float Stride;
            public float LimpSide;
            public float Limp;
            public float ArmDroopLeft;
            public float ArmDroopRight;
            public float Sway;
        }

        private readonly List<AnimatedPart> parts = new List<AnimatedPart>();
        private Enemy enemy;
        private Transform rig;
        private HitFlash flash;
        private Gait gait;
        private ParticleSystem tarDrip;
        private ParticleSystem burnFlames;

        private float phase;
        private float moving;
        private float bank;
        private float lastYaw;
        private float twitch;
        private float twitchDirection;
        private float flapPhase;
        private float glideRemaining;
        private float glideCooldown;
        private float deathTime = -1f;
        private float voiceTimer;
        private float lastStepSign;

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

            gait = new Gait
            {
                Seed = Random.Range(0f, 100f),
                Stride = Random.Range(0.85f, 1.15f),
                LimpSide = Random.value < 0.5f ? -1f : 1f,
                Limp = Random.Range(0.15f, 0.55f),
                ArmDroopLeft = Random.Range(0f, 25f),
                ArmDroopRight = Random.Range(0f, 25f),
                Sway = Random.Range(0.7f, 1.3f)
            };
            phase = Random.Range(0f, Mathf.PI * 2f);
            flapPhase = Random.value;
            glideCooldown = Random.Range(2f, 5f);
            voiceTimer = Random.Range(1f, 6f);
            lastYaw = transform.eulerAngles.y;

            tarDrip = Effects.CreateAttached(EffectKind.TarDrip, transform, Vector3.up * owner.Definition.bodyHeight * 0.6f);
            burnFlames = Effects.CreateAttached(EffectKind.BurnFlames, transform, Vector3.up * owner.Definition.bodyHeight * 0.3f);
        }

        private Transform Spawn(ModelPart part, Transform parent, Vector3 localPosition)
        {
            var go = VisualFactory.CreateMesh(part.Role.ToString(), part.Mesh, parent, null, Layers.Field);
            go.transform.localPosition = localPosition;
            parts.Add(new AnimatedPart
            {
                Transform = go.transform,
                Role = part.Role,
                RestPosition = localPosition,
                Side = Mathf.Sign(part.Pivot.x) * (Mathf.Abs(part.Pivot.x) > 0.01f ? 1f : 0f)
            });
            return go.transform;
        }

        // ---- Frame loop -------------------------------------------------------------------------

        private void LateUpdate()
        {
            if (enemy == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (deathTime >= 0f)
            {
                AnimateDeath(dt);
                return;
            }

            UpdateStatusEffects();
            UpdateMotionState(dt);
            UpdateVoice(dt);

            switch (enemy.Definition.type)
            {
                case EnemyType.Wraith: AnimateWraith(dt); break;
                case EnemyType.Gargoyle: AnimateGargoyle(dt); break;
                case EnemyType.Spider: AnimateSpider(dt); break;
                case EnemyType.Hollow: AnimateWalker(dt, 0.45f, 0f, 1f); break;
                case EnemyType.GigaShambler: AnimateGiga(dt); break;
                default: AnimateWalker(dt, 1f, gait.Limp, 1f); break;
            }
        }

        private void UpdateMotionState(float dt)
        {
            float speed = enemy.Velocity.magnitude;
            float target = Mathf.Clamp01(speed / Mathf.Max(0.1f, enemy.Definition.speed));
            moving = Mathf.MoveTowards(moving, target, dt * 3f);

            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            lastYaw = yaw;
            bank = Mathf.Lerp(bank, Mathf.Clamp(-yawRate * 0.15f, -28f, 28f), 1f - Mathf.Exp(-4f * dt));
        }

        /// <summary>Smooth noise in -1..1, unique to this enemy and channel.</summary>
        private float Noise(float channel, float frequency) =>
            Mathf.PerlinNoise(gait.Seed + channel * 7.31f, Time.time * frequency) * 2f - 1f;

        private float Lunge => enemy.IsAttacking ? Mathf.Sin(enemy.AttackAnimation / 0.45f * Mathf.PI) : 0f;

        /// <summary>Eases a part toward its target pose; low stiffness gives loose, trailing motion.</summary>
        private void Pose(AnimatedPart part, Quaternion target, float stiffness, float dt)
        {
            part.Current = Quaternion.Slerp(part.Current, target, 1f - Mathf.Exp(-stiffness * dt));
            part.Transform.localRotation = part.Current;
        }

        // ---- Humanoid walkers -------------------------------------------------------------------

        /// <param name="sway">How loose and drunken the walk is.</param>
        /// <param name="limp">How much one leg drags.</param>
        /// <param name="tempo">Stride speed multiplier.</param>
        private void AnimateWalker(float dt, float sway, float limp, float tempo)
        {
            float speed = enemy.Velocity.magnitude;
            phase += dt * (moving > 0.05f ? (2.2f + speed * 1.6f) * gait.Stride * tempo : 0.6f);
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);
            float lunge = Lunge;
            float looseness = sway * gait.Sway;

            // The strong leg lands hard, pitching the body forward in a lurch.
            float lurch = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase * 2f + 0.6f)), 3f) * 9f * moving * looseness;

            if (twitch > 0f) twitch -= dt;
            else if (Random.value < dt * 0.25f * looseness)
            {
                twitch = 0.18f;
                twitchDirection = Random.Range(-1f, 1f);
            }

            foreach (var part in parts)
            {
                bool dragging = part.Side == gait.LimpSide;
                switch (part.Role)
                {
                    case PartRole.LegLeft:
                    case PartRole.LegRight:
                    {
                        float swing = (part.Role == PartRole.LegLeft ? s : -s) * 32f * moving;
                        if (dragging) swing *= 1f - limp;
                        float splay = dragging ? 8f * limp * moving : 0f;
                        Pose(part, Quaternion.Euler(swing, part.Side * splay, part.Side * 2f), 18f, dt);
                        break;
                    }
                    case PartRole.Body:
                    {
                        float pitch = 3f + lurch + Noise(1f, 0.5f) * 3f * looseness + lunge * 16f;
                        float roll = s * 7f * moving * looseness + Noise(2f, 0.35f) * 5f * looseness + bank * 0.2f;
                        float yaw = c * 6f * moving * looseness;
                        Pose(part, Quaternion.Euler(pitch, yaw, roll), 9f, dt);
                        break;
                    }
                    case PartRole.Head:
                    {
                        float pitch = Noise(3f, 0.7f) * 14f * looseness - lurch * 0.7f;
                        float yaw = Noise(4f, 0.3f) * 24f * looseness + (twitch > 0f ? twitchDirection * 35f : 0f);
                        float roll = Noise(5f, 0.45f) * 18f * looseness - s * 5f * moving;
                        Pose(part, Quaternion.Euler(pitch, yaw, roll), twitch > 0f ? 22f : 5f, dt);
                        break;
                    }
                    case PartRole.ArmLeft:
                    case PartRole.ArmRight:
                    {
                        float droop = part.Role == PartRole.ArmLeft ? gait.ArmDroopLeft : gait.ArmDroopRight;
                        float swing = (part.Role == PartRole.ArmLeft ? -s : s) * 14f * moving * looseness;
                        float pitch = droop * looseness + swing + Noise(6f + part.Side, 0.8f) * 9f * looseness - lunge * 65f;
                        float roll = Noise(8f + part.Side, 0.6f) * 7f * looseness;
                        Pose(part, Quaternion.Euler(pitch, part.Side * -6f * lunge, roll), 6f, dt);
                        break;
                    }
                }
            }

            // Bob on each step, with an extra dip as weight drops onto the bad leg.
            float bob = -Mathf.Abs(s) * 0.05f * moving;
            float dip = -Mathf.Max(0f, s * -gait.LimpSide) * 0.05f * limp * moving;
            rig.localPosition = new Vector3(0f, bob + dip, 0f);

            if (enemy.Definition.type == EnemyType.Hollow)
            {
                float stepSign = Mathf.Sign(s);
                if (moving > 0.3f && stepSign != lastStepSign)
                    SoundPlayer.PlayField(SoundId.HollowClank, transform.position, 0.12f, Random.Range(0.8f, 1.1f));
                lastStepSign = stepSign;
            }
        }

        // ---- Giga shambler -----------------------------------------------------------------------

        /// <summary>
        /// A slow, ground-shaking stomp: the whole bulk rolls onto each planted leg, the long arms swing late
        /// like dead weight, and an attack heaves both fists overhead to slam them down.
        /// </summary>
        private void AnimateGiga(float dt)
        {
            float speed = enemy.Velocity.magnitude;
            phase += dt * (moving > 0.05f ? (1.6f + speed * 1.4f) * gait.Stride : 0.5f);
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);
            float lunge = Lunge;
            // Sharp at each footfall, so the body drops hard and then heaves back up.
            float stomp = Mathf.Pow(1f - Mathf.Abs(s), 4f) * moving;

            foreach (var part in parts)
            {
                switch (part.Role)
                {
                    case PartRole.LegLeft:
                    case PartRole.LegRight:
                    {
                        float swing = (part.Role == PartRole.LegLeft ? s : -s) * 24f * moving;
                        Pose(part, Quaternion.Euler(swing, 0f, part.Side * (4f + stomp * 3f)), 12f, dt);
                        break;
                    }
                    case PartRole.Body:
                    {
                        float pitch = 4f + stomp * 6f + Noise(1f, 0.3f) * 2f + lunge * 14f;
                        float roll = s * 9f * moving + Noise(2f, 0.25f) * 2f + bank * 0.15f;
                        float yaw = c * 7f * moving;
                        Pose(part, Quaternion.Euler(pitch, yaw, roll), 6f, dt);
                        break;
                    }
                    case PartRole.Head:
                    {
                        float pitch = Noise(3f, 0.4f) * 8f - stomp * 6f - lunge * 18f;
                        float yaw = Noise(4f, 0.2f) * 18f;
                        float roll = -s * 6f * moving + Noise(5f, 0.3f) * 6f;
                        Pose(part, Quaternion.Euler(pitch, yaw, roll), 4f, dt);
                        break;
                    }
                    case PartRole.ArmLeft:
                    case PartRole.ArmRight:
                    {
                        float swing = (part.Role == PartRole.ArmLeft ? -s : s) * 20f * moving;
                        float pitch = swing + stomp * 8f + Noise(6f + part.Side, 0.5f) * 4f - lunge * 150f;
                        float roll = part.Side * (6f + moving * 4f) - part.Side * lunge * 20f;
                        Pose(part, Quaternion.Euler(pitch, 0f, roll), lunge > 0.01f ? 9f : 3.5f, dt);
                        break;
                    }
                }
            }

            rig.localPosition = new Vector3(0f, -stomp * 0.14f + moving * 0.04f, 0f);

            float stepSign = Mathf.Sign(s);
            if (moving > 0.3f && stepSign != lastStepSign)
            {
                Vector3 foot = transform.position + transform.right * (0.56f * -stepSign) + transform.forward * 0.2f;
                Effects.Burst(EffectKind.Dust, foot, 0.9f);
                SoundPlayer.PlayField(SoundId.GigaStomp, foot, 0.5f, Random.Range(0.85f, 1.05f));
            }
            lastStepSign = stepSign;
        }

        // ---- Wraith -----------------------------------------------------------------------------

        private void AnimateWraith(float dt)
        {
            float t = Time.time + gait.Seed;
            float lunge = Lunge;

            foreach (var part in parts)
            {
                switch (part.Role)
                {
                    case PartRole.Body:
                    {
                        float pitch = moving * 16f + Noise(1f, 0.4f) * 5f + lunge * 22f;
                        float roll = bank + Noise(2f, 0.35f) * 7f;
                        float yaw = Noise(3f, 0.25f) * 10f;
                        Pose(part, Quaternion.Euler(pitch, yaw, roll), 4f, dt);
                        part.Transform.localScale = new Vector3(1f + Noise(4f, 1.6f) * 0.06f, 1f + Noise(5f, 1.3f) * 0.05f, 1f + Noise(6f, 1.7f) * 0.06f);
                        break;
                    }
                    case PartRole.Head:
                    {
                        float pitch = -moving * 10f + Noise(7f, 0.5f) * 12f;
                        float yaw = Noise(8f, 0.3f) * 22f;
                        float roll = Noise(9f, 0.4f) * 16f;
                        Pose(part, Quaternion.Euler(pitch, yaw, roll), 3f, dt);
                        break;
                    }
                    case PartRole.ArmLeft:
                    case PartRole.ArmRight:
                    {
                        float reach = Mathf.Sin(t * 1.4f + part.Side * 1.3f) * 14f;
                        float pitch = -8f - moving * 14f + reach + Noise(10f + part.Side, 0.6f) * 10f - lunge * 55f;
                        float roll = part.Side * (Mathf.Sin(t * 0.9f + part.Side) * 12f + 6f);
                        Pose(part, Quaternion.Euler(pitch, part.Side * Noise(12f, 0.5f) * 10f, roll), 3.5f, dt);
                        break;
                    }
                }
            }

            float hover = Mathf.Sin(t * 1.3f) * 0.12f + Mathf.Sin(t * 2.9f) * 0.04f;
            rig.localPosition = new Vector3(Noise(13f, 0.3f) * 0.08f, hover, 0f);
        }

        // ---- Gargoyle ---------------------------------------------------------------------------

        /// <summary>Wing position over one beat: a fast, powerful downstroke and a slower recovery. 1 = up, -1 = down.</summary>
        private static float WingStroke(float p)
        {
            const float down = 0.35f;
            if (p < down) return Mathf.Lerp(1f, -1f, Mathf.SmoothStep(0f, 1f, p / down));
            return Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, (p - down) / (1f - down)));
        }

        private void AnimateGargoyle(float dt)
        {
            float lunge = Lunge;

            // Glide for a moment now and then instead of flapping.
            if (glideRemaining > 0f) glideRemaining -= dt;
            else
            {
                glideCooldown -= dt;
                if (glideCooldown <= 0f && moving > 0.5f && lunge <= 0f)
                {
                    glideRemaining = Random.Range(1f, 1.8f);
                    glideCooldown = Random.Range(3f, 6f);
                }
            }
            bool gliding = glideRemaining > 0f;
            if (!gliding) flapPhase = Mathf.Repeat(flapPhase + dt * (1.6f + moving * 0.6f), 1f);
            float stroke = gliding ? 0.15f + Noise(1f, 3f) * 0.05f : WingStroke(flapPhase);
            float downstrokeLift = gliding ? 0f : Mathf.Max(0f, -stroke) * 0.12f;

            foreach (var part in parts)
            {
                switch (part.Role)
                {
                    case PartRole.WingLeft:
                    case PartRole.WingRight:
                    {
                        // Positive stroke raises each wingtip.
                        float roll = part.Side * (stroke * 48f + 8f);
                        float sweep = part.Side * stroke * 14f;
                        float twist = gliding ? 4f : -stroke * 10f;
                        if (lunge > 0f) roll = Mathf.Lerp(roll, part.Side * 50f, lunge);
                        Pose(part, Quaternion.Euler(twist, sweep, roll), gliding ? 6f : 30f, dt);
                        break;
                    }
                    case PartRole.Body:
                    {
                        float pitch = 14f * moving + stroke * 4f + lunge * 28f;
                        float roll = bank + Noise(2f, 0.4f) * 4f;
                        Pose(part, Quaternion.Euler(pitch, Noise(3f, 0.3f) * 6f, roll), 6f, dt);
                        break;
                    }
                    case PartRole.Head:
                    {
                        float pitch = -moving * 14f + Noise(4f, 0.6f) * 10f + lunge * 10f;
                        float yaw = Noise(5f, 0.35f) * 35f;
                        Pose(part, Quaternion.Euler(pitch, yaw, Noise(6f, 0.5f) * 8f), 5f, dt);
                        break;
                    }
                    case PartRole.ArmLeft:
                    case PartRole.ArmRight:
                    {
                        float pitch = 22f + stroke * 6f + Noise(7f + part.Side, 0.7f) * 6f - lunge * 80f;
                        Pose(part, Quaternion.Euler(pitch, 0f, part.Side * -8f), 8f, dt);
                        break;
                    }
                    case PartRole.LegLeft:
                    case PartRole.LegRight:
                    {
                        float dangle = 26f + stroke * 9f + Noise(9f + part.Side, 0.5f) * 10f;
                        Pose(part, Quaternion.Euler(dangle, 0f, part.Side * 4f), 4f, dt);
                        break;
                    }
                }
            }

            rig.localPosition = Vector3.Lerp(rig.localPosition, new Vector3(0f, downstrokeLift - (gliding ? 0.05f : 0f), 0f), 1f - Mathf.Exp(-6f * dt));
        }

        // ---- Spider -----------------------------------------------------------------------------

        private void AnimateSpider(float dt)
        {
            float speed = enemy.Velocity.magnitude;
            phase += dt * (moving > 0.05f ? speed * 7f * gait.Stride : 1.5f);
            float s = Mathf.Sin(phase);
            float lunge = Lunge;

            foreach (var part in parts)
            {
                switch (part.Role)
                {
                    case PartRole.LegsA:
                    case PartRole.LegsB:
                    {
                        float sign = part.Role == PartRole.LegsA ? 1f : -1f;
                        float lift = Mathf.Max(0f, s * sign) * 22f * moving;
                        float stride = s * sign * 16f * moving + Noise(part.RestPosition.z * 10f + part.Side, 2f) * 4f;
                        Pose(part, Quaternion.Euler(lift * 0.2f, stride, part.Side * lift), 25f, dt);
                        break;
                    }
                    case PartRole.Body:
                    {
                        float pitch = moving * 6f - lunge * 20f + Noise(1f, 2f) * 2f;
                        Pose(part, Quaternion.Euler(pitch, s * 4f * moving, bank * 0.3f), 14f, dt);
                        break;
                    }
                }
            }
            rig.localPosition = new Vector3(0f, Mathf.Abs(s) * 0.025f * moving + lunge * 0.08f, 0f);
        }

        // ---- Status, voice and death ------------------------------------------------------------

        private void UpdateStatusEffects()
        {
            SetEmitting(tarDrip, enemy.IsTarred);
            SetEmitting(burnFlames, enemy.IsBurning);
        }

        private static void SetEmitting(ParticleSystem system, bool emitting)
        {
            if (system == null) return;
            if (emitting && !system.isEmitting) system.Play(true);
            else if (!emitting && system.isEmitting) system.Stop(true);
        }

        /// <summary>Occasional groans, wails and screeches so the dead are heard before they are seen.</summary>
        private void UpdateVoice(float dt)
        {
            voiceTimer -= dt;
            if (voiceTimer > 0f) return;
            SoundId? voice = null;
            float volume = 0.45f;
            switch (enemy.Definition.type)
            {
                case EnemyType.Shambler: voice = SoundId.ShamblerGroan; voiceTimer = Random.Range(5f, 11f); break;
                case EnemyType.GigaShambler: voice = SoundId.GigaRoar; voiceTimer = Random.Range(5f, 9f); volume = 0.9f; break;
                case EnemyType.Wraith: voice = SoundId.WraithWail; voiceTimer = Random.Range(6f, 12f); break;
                case EnemyType.Spider: voice = SoundId.SpiderSkitter; voiceTimer = Random.Range(3f, 7f); volume = 0.3f; break;
                case EnemyType.Gargoyle: voice = SoundId.GargoyleScreech; voiceTimer = Random.Range(6f, 11f); volume = 0.6f; break;
                default: voiceTimer = 10f; break;
            }
            if (voice.HasValue)
                SoundPlayer.PlayField(voice.Value, enemy.HitCenter, volume, Random.Range(0.85f, 1.15f));
        }

        private void AnimateDeath(float dt)
        {
            deathTime += dt;
            SetEmitting(tarDrip, false);
            SetEmitting(burnFlames, false);
            float t = deathTime / DeathDuration;
            rig.localRotation = Quaternion.Slerp(rig.localRotation, Quaternion.Euler(-80f, 0f, bank * 0.5f), 1f - Mathf.Exp(-6f * dt));
            rig.localPosition = Vector3.down * Mathf.Max(0f, t - 0.35f) * enemy.Definition.bodyHeight * 1.2f;
            foreach (var part in parts)
                if (part.Role != PartRole.Body)
                    Pose(part, Quaternion.Euler(Noise(20f + part.Side, 3f) * 30f, 0f, part.Side * 25f), 3f, dt);
        }
    }
}
