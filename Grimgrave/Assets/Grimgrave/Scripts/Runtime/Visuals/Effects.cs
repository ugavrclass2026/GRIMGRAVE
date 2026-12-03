using System.Collections.Generic;
using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Visuals
{
    public enum EffectKind
    {
        FireBurst,
        DeathSmoke,
        Dust,
        HolySparkle,
        PoisonPuff,
        TarSplat,
        Sparks,
        GoldSparkle,
        Blood,
        CursedBurst,
        MoonShatter,
        Embers,
        // Looping, attached effects
        TarDrip,
        BurnFlames,
        SmokeColumn,
        GoldSparkleLoop,
        CursedWisps,
        MoonMotes,
        GroundFog,
        Fireflies
    }

    /// <summary>
    /// Particle effects. One shared system per burst type emits on demand anywhere in the world; looping effects
    /// get their own system attached to an object. Fire is layered from animated flame tongues, a hot core, a
    /// soft glow, rising embers and smoke.
    /// </summary>
    public static class Effects
    {
        private static readonly Dictionary<EffectKind, ParticleSystem> BurstSystems = new Dictionary<EffectKind, ParticleSystem>();
        private static readonly Dictionary<Color, Material> Beacons = new Dictionary<Color, Material>();
        private static Transform root;
        private static Material ghost;

        private struct Style
        {
            public Color ColorA, ColorB;
            public float Size, Lifetime, Speed, Gravity, Spread;
            public int Count;
            public bool Additive;
            public bool Upward;
        }

        private static Style StyleFor(EffectKind kind)
        {
            switch (kind)
            {
                case EffectKind.FireBurst: return new Style { ColorA = Color.white, ColorB = new Color(1f, 0.85f, 0.7f), Size = 0.9f, Lifetime = 0.7f, Speed = 2.2f, Gravity = -0.5f, Spread = 0.4f, Count = 26, Additive = true, Upward = true };
                case EffectKind.DeathSmoke: return new Style { ColorA = new Color(0.12f, 0.11f, 0.13f, 0.7f), ColorB = new Color(0.25f, 0.28f, 0.22f, 0.5f), Size = 0.9f, Lifetime = 1.6f, Speed = 0.8f, Gravity = -0.15f, Spread = 0.4f, Count = 10, Upward = true };
                case EffectKind.Dust: return new Style { ColorA = new Color(0.35f, 0.32f, 0.3f, 0.6f), ColorB = new Color(0.25f, 0.22f, 0.2f, 0.4f), Size = 1.1f, Lifetime = 1.6f, Speed = 1.8f, Gravity = 0.05f, Spread = 1f, Count = 16 };
                case EffectKind.HolySparkle: return new Style { ColorA = Palette.Holy, ColorB = new Color(1f, 1f, 0.85f), Size = 0.15f, Lifetime = 1.1f, Speed = 2f, Gravity = -0.4f, Spread = 0.8f, Count = 26, Additive = true, Upward = true };
                case EffectKind.PoisonPuff: return new Style { ColorA = new Color(0.4f, 0.9f, 0.3f, 0.7f), ColorB = new Color(0.2f, 0.5f, 0.15f, 0.5f), Size = 0.45f, Lifetime = 0.9f, Speed = 0.6f, Gravity = -0.1f, Spread = 0.2f, Count = 6 };
                case EffectKind.TarSplat: return new Style { ColorA = new Color(0.05f, 0.04f, 0.04f), ColorB = new Color(0.12f, 0.1f, 0.08f), Size = 0.35f, Lifetime = 0.8f, Speed = 4f, Gravity = 1.6f, Spread = 0.4f, Count = 22 };
                case EffectKind.Sparks: return new Style { ColorA = new Color(1f, 0.75f, 0.35f), ColorB = new Color(1f, 0.45f, 0.1f), Size = 0.06f, Lifetime = 0.6f, Speed = 4f, Gravity = 1.2f, Spread = 0.15f, Count = 18, Additive = true, Upward = true };
                case EffectKind.GoldSparkle: return new Style { ColorA = Palette.Gold, ColorB = new Color(1f, 0.95f, 0.6f), Size = 0.12f, Lifetime = 1.2f, Speed = 1.8f, Gravity = 0.3f, Spread = 0.5f, Count = 22, Additive = true, Upward = true };
                case EffectKind.Blood: return new Style { ColorA = new Color(0.35f, 0.02f, 0.04f), ColorB = new Color(0.18f, 0.25f, 0.12f), Size = 0.14f, Lifetime = 0.6f, Speed = 3f, Gravity = 1.5f, Spread = 0.1f, Count = 12 };
                case EffectKind.CursedBurst: return new Style { ColorA = Palette.Cursed, ColorB = new Color(0.1f, 0.5f, 0.3f), Size = 0.35f, Lifetime = 1.2f, Speed = 3f, Gravity = -0.3f, Spread = 0.5f, Count = 30, Additive = true, Upward = true };
                case EffectKind.MoonShatter: return new Style { ColorA = Palette.Moonstone, ColorB = Color.white, Size = 0.2f, Lifetime = 1.4f, Speed = 5f, Gravity = 0.8f, Spread = 0.3f, Count = 40, Additive = true };
                default: return new Style { ColorA = Palette.Ember, ColorB = new Color(1f, 0.8f, 0.3f), Size = 0.06f, Lifetime = 1.2f, Speed = 1.2f, Gravity = -0.5f, Spread = 0.3f, Count = 10, Additive = true, Upward = true };
            }
        }

        private static Transform Root
        {
            get
            {
                if (root == null)
                {
                    root = new GameObject("Effects").transform;
                    BurstSystems.Clear();
                }
                return root;
            }
        }

        private static bool FieldVisible => Game.Manager == null || Game.LocalRole == PlayerRole.Trooper;

        // ---- Bursts -----------------------------------------------------------------------------

        public static void Burst(EffectKind kind, Vector3 position, float scale = 1f)
        {
            if (!FieldVisible) return;
            var system = GetBurstSystem(kind);
            var style = StyleFor(kind);
            int count = Mathf.Max(1, Mathf.RoundToInt(style.Count * Mathf.Sqrt(scale)));
            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                if (style.Upward) direction.y = Mathf.Abs(direction.y) + 0.3f;
                emit.position = position + Random.insideUnitSphere * style.Spread * scale;
                emit.velocity = direction.normalized * style.Speed * Random.Range(0.5f, 1.1f) * Mathf.Sqrt(scale);
                emit.startSize = style.Size * Random.Range(0.6f, 1.3f) * Mathf.Sqrt(scale);
                emit.startLifetime = style.Lifetime * Random.Range(0.7f, 1.2f);
                emit.startColor = Color.Lerp(style.ColorA, style.ColorB, Random.value);
                emit.rotation = Random.Range(0f, 360f);
                system.Emit(emit, 1);
            }
            if (kind == EffectKind.FireBurst) Burst(EffectKind.Embers, position, scale);
        }

        /// <summary>A gout of flame toward <paramref name="direction"/>, used by the scorcher tower.</summary>
        public static void FlameJet(Vector3 origin, Vector3 direction, float length, float duration)
        {
            if (!FieldVisible) return;
            var system = GetBurstSystem(EffectKind.FireBurst);
            var emit = new ParticleSystem.EmitParams();
            Vector3 forward = direction.normalized;
            for (int i = 0; i < 55; i++)
            {
                Vector3 spread = Vector3.Slerp(forward, Random.onUnitSphere, Random.Range(0.04f, 0.16f)).normalized;
                emit.position = origin + forward * Random.Range(0f, 0.3f);
                emit.velocity = spread * length / Mathf.Max(0.2f, duration) * Random.Range(0.55f, 1.1f);
                emit.startSize = Random.Range(0.5f, 1.1f);
                emit.startLifetime = duration * Random.Range(0.6f, 1f);
                emit.startColor = Color.white;
                emit.rotation = Random.Range(0f, 360f);
                system.Emit(emit, 1);
            }
            Burst(EffectKind.Embers, origin + forward * length * 0.6f, 1.5f);
        }

        private static ParticleSystem GetBurstSystem(EffectKind kind)
        {
            var parent = Root;
            if (BurstSystems.TryGetValue(kind, out var existing) && existing != null) return existing;
            var style = StyleFor(kind);
            bool fire = kind == EffectKind.FireBurst;
            var system = CreateSystem(kind.ToString(), parent, Layers.Field,
                fire ? VisualFactory.Assets.particleFire : style.Additive ? VisualFactory.Assets.particleAdditive : VisualFactory.Assets.particleAlpha);
            var main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = style.Gravity;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            if (fire)
            {
                FireLook(system, 0.5f);
                StretchAlongVelocity(system, 0.06f, 1.1f);
            }
            else
            {
                FadeAndShrink(system, kind == EffectKind.Dust || kind == EffectKind.DeathSmoke || kind == EffectKind.PoisonPuff);
                var drag = system.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.drag = 1.5f;
            }
            system.Play();
            BurstSystems[kind] = system;
            return system;
        }

        /// <summary>An expanding, fading ring on the ground.</summary>
        public static void Ring(Vector3 position, float radius, Color color, float duration)
        {
            if (!FieldVisible) return;
            var go = VisualFactory.CreateMesh("Ring", ModelLibrary.UnitRing(), Root, VisualFactory.Assets.unlitAdditive, Layers.Field);
            go.transform.position = position;
            go.AddComponent<RingPulse>().Play(radius, color, duration);
        }

        // ---- Fire -------------------------------------------------------------------------------

        /// <summary>
        /// A layered fire under <paramref name="parent"/>: licking flame tongues, a white-hot core, a soft glow,
        /// embers and (optionally) smoke. Returns the root system; playing or stopping it drives every layer.
        /// </summary>
        public static ParticleSystem CreateFire(Transform parent, Vector3 localPosition, float size, int layer = Layers.Field,
            bool smoke = true, bool autoPlay = false)
        {
            var assets = VisualFactory.Assets;

            // Flame tongues: the body of the fire.
            var flames = CreateSystem("Fire", parent, layer, assets.particleFire);
            flames.transform.localPosition = localPosition;
            flames.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = flames.main;
            main.loop = true;
            main.playOnAwake = autoPlay;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f * size, 0.9f * size);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f * size, 1f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            main.gravityModifier = -0.12f * size;
            main.maxParticles = 160;
            main.prewarm = autoPlay;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.85f, 0.7f));
            var emission = flames.emission;
            emission.rateOverTime = 30f + 30f * size;
            var shape = flames.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.34f * size;
            FireLook(flames, size);

            // Core: a tight, bright heart at the base.
            var core = Child("Core", flames, assets.particleFire);
            var coreMain = core.main;
            coreMain.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
            coreMain.startSpeed = new ParticleSystem.MinMaxCurve(0.1f * size, 0.35f * size);
            coreMain.startSize = new ParticleSystem.MinMaxCurve(0.4f * size, 0.6f * size);
            coreMain.startColor = new Color(1f, 0.95f, 0.75f);
            coreMain.prewarm = autoPlay;
            core.emission.SetRate(18f + 14f * size);
            var coreShape = core.shape;
            coreShape.shapeType = ParticleSystemShapeType.Cone;
            coreShape.angle = 4f;
            coreShape.radius = 0.15f * size;
            FireLook(core, size * 0.5f);

            // Glow: a soft, breathing halo that sells the light.
            var glow = Child("Glow", flames, assets.particleAdditive);
            var glowMain = glow.main;
            glowMain.startLifetime = 0.6f;
            glowMain.startSpeed = 0f;
            glowMain.startSize = new ParticleSystem.MinMaxCurve(2.2f * size, 2.8f * size);
            glowMain.startColor = new Color(1f, 0.45f, 0.12f, 0.16f);
            glow.emission.SetRate(6f);
            var glowShape = glow.shape;
            glowShape.enabled = false;
            glow.transform.localPosition = new Vector3(0f, 0f, 0.35f * size);
            FadeAndShrink(glow, false, false);

            // Embers drifting up on the heat.
            var embers = Child("Embers", flames, assets.particleAdditive);
            var emberMain = embers.main;
            emberMain.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            emberMain.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * size, 2f * size);
            emberMain.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            emberMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.25f), new Color(1f, 0.4f, 0.08f));
            emberMain.gravityModifier = -0.05f;
            embers.emission.SetRate(4f + 6f * size);
            var emberShape = embers.shape;
            emberShape.shapeType = ParticleSystemShapeType.Cone;
            emberShape.angle = 20f;
            emberShape.radius = 0.25f * size;
            var emberNoise = embers.noise;
            emberNoise.enabled = true;
            emberNoise.strength = 0.8f;
            emberNoise.frequency = 1.5f;
            emberNoise.quality = ParticleSystemNoiseQuality.Low;
            FadeAndShrink(embers, false);

            if (smoke)
            {
                var plume = Child("Smoke", flames, assets.particleAlpha);
                var smokeMain = plume.main;
                smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3f);
                smokeMain.startSpeed = new ParticleSystem.MinMaxCurve(0.4f * size, 0.9f * size);
                smokeMain.startSize = new ParticleSystem.MinMaxCurve(0.6f * size, 1.1f * size);
                smokeMain.startColor = new ParticleSystem.MinMaxGradient(new Color(0.07f, 0.06f, 0.06f, 0.45f), new Color(0.16f, 0.14f, 0.13f, 0.35f));
                plume.emission.SetRate(3f + 3f * size);
                var smokeShape = plume.shape;
                smokeShape.shapeType = ParticleSystemShapeType.Cone;
                smokeShape.angle = 15f;
                smokeShape.radius = 0.2f * size;
                plume.transform.localPosition = new Vector3(0f, 0f, 0.7f * size);
                var smokeNoise = plume.noise;
                smokeNoise.enabled = true;
                smokeNoise.strength = 0.3f;
                smokeNoise.frequency = 0.6f;
                smokeNoise.quality = ParticleSystemNoiseQuality.Low;
                FadeAndShrink(plume, true);
            }

            if (autoPlay) flames.Play(true);
            return flames;
        }

        /// <summary>A small, steady candle flame.</summary>
        public static ParticleSystem CreateCandleFlame(Transform parent, Vector3 localPosition, int layer)
        {
            var flame = CreateSystem("Candle Flame", parent, layer, VisualFactory.Assets.particleFire);
            flame.transform.localPosition = localPosition;
            flame.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = flame.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.9f, 0.75f));
            main.maxParticles = 20;
            flame.emission.SetRate(16f);
            var shape = flame.shape;
            shape.enabled = false;
            FireLook(flame, 0.05f, false);
            flame.Play();
            return flame;
        }

        /// <summary>The flamethrower's stream: a roaring cone of flame attached to the nozzle.</summary>
        public static ParticleSystem CreateFlameStream(Transform parent, Vector3 localPosition, float length)
        {
            var stream = CreateSystem("Flame Stream", parent, 0, VisualFactory.Assets.particleFire);
            stream.transform.localPosition = localPosition;
            var main = stream.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(length / 0.5f, length / 0.34f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.85f, 0.7f));
            main.gravityModifier = -0.2f;
            main.maxParticles = 260;
            stream.emission.SetRate(170f);
            var shape = stream.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.02f;
            FireLook(stream, 0.6f);
            StretchAlongVelocity(stream, 0.035f, 1.4f);
            var size = stream.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.5f, 2.8f), new Keyframe(1f, 3.8f)));

            // A soft, hot glow running down the middle of the jet to fill gaps between tongues.
            var glow = Child("Stream Glow", stream, VisualFactory.Assets.particleAdditive);
            var glowMain = glow.main;
            glowMain.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.3f);
            glowMain.startSpeed = new ParticleSystem.MinMaxCurve(length / 0.45f, length / 0.32f);
            glowMain.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            glowMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.6f, 0.2f, 0.35f), new Color(1f, 0.85f, 0.45f, 0.3f));
            glow.emission.SetRate(60f);
            var glowShape = glow.shape;
            glowShape.shapeType = ParticleSystemShapeType.Cone;
            glowShape.angle = 5f;
            glowShape.radius = 0.02f;
            FadeAndShrink(glow, true);
            var drag = stream.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 2.2f;

            var embers = Child("Stream Embers", stream, VisualFactory.Assets.particleAdditive);
            var emberMain = embers.main;
            emberMain.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            emberMain.startSpeed = new ParticleSystem.MinMaxCurve(length / 0.6f, length / 0.4f);
            emberMain.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
            emberMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.45f, 0.1f));
            emberMain.gravityModifier = 0.4f;
            embers.emission.SetRate(25f);
            var emberShape = embers.shape;
            emberShape.shapeType = ParticleSystemShapeType.Cone;
            emberShape.angle = 14f;
            emberShape.radius = 0.02f;
            FadeAndShrink(embers, false);

            var smoke = Child("Stream Smoke", stream, VisualFactory.Assets.particleAlpha);
            var smokeMain = smoke.main;
            smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            smokeMain.startSpeed = new ParticleSystem.MinMaxCurve(length / 0.9f, length / 0.6f);
            smokeMain.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            smokeMain.startColor = new ParticleSystem.MinMaxGradient(new Color(0.08f, 0.07f, 0.07f, 0.35f), new Color(0.15f, 0.13f, 0.12f, 0.25f));
            smokeMain.gravityModifier = -0.3f;
            smoke.emission.SetRate(14f);
            var smokeShape = smoke.shape;
            smokeShape.shapeType = ParticleSystemShapeType.Cone;
            smokeShape.angle = 12f;
            smokeShape.radius = 0.05f;
            var smokeDrag = smoke.limitVelocityOverLifetime;
            smokeDrag.enabled = true;
            smokeDrag.drag = 2.5f;
            FadeAndShrink(smoke, true);
            return stream;
        }

        /// <summary>Streaks particles along their motion, so a jet of flame reads as one continuous tongue.</summary>
        private static void StretchAlongVelocity(ParticleSystem system, float velocityScale, float lengthScale)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = lengthScale;
            var rotation = system.rotationOverLifetime;
            rotation.enabled = false;
        }

        /// <summary>Colour, flicker, turbulence and growth shared by every flame.</summary>
        private static void FireLook(ParticleSystem system, float size, bool turbulent = true)
        {
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 4;
            sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 15f);
            sheet.cycleCount = 2;

            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.92f, 0.65f), 0f),
                    new GradientColorKey(new Color(1f, 0.62f, 0.18f), 0.25f),
                    new GradientColorKey(new Color(0.95f, 0.3f, 0.06f), 0.6f),
                    new GradientColorKey(new Color(0.45f, 0.08f, 0.03f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.85f, 0.5f),
                    new GradientAlphaKey(0f, 1f)
                });
            color.color = gradient;

            var sizeOverLife = system.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.25f)));

            var rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

            if (!turbulent) return;
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = Mathf.Clamp(0.5f * size, 0.08f, 0.8f);
            noise.frequency = 1.4f;
            noise.scrollSpeed = 1.2f;
            noise.quality = ParticleSystemNoiseQuality.Low;
        }

        // ---- Other attached loops ---------------------------------------------------------------

        /// <summary>Creates a looping effect under <paramref name="parent"/>. Status effects start stopped; ambient ones play.</summary>
        public static ParticleSystem CreateAttached(EffectKind kind, Transform parent, Vector3 localPosition, int layer = Layers.Field)
        {
            if (kind == EffectKind.BurnFlames)
                return CreateFire(parent, localPosition, 0.45f, layer, smoke: false);

            bool additive = kind != EffectKind.TarDrip && kind != EffectKind.SmokeColumn && kind != EffectKind.GroundFog;
            var assets = VisualFactory.Assets;
            var system = CreateSystem(kind.ToString(), parent, layer, additive ? assets.particleAdditive : assets.particleAlpha);
            system.transform.localPosition = localPosition;
            var main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;

            switch (kind)
            {
                case EffectKind.TarDrip:
                    Configure(main, new Color(0.05f, 0.04f, 0.04f), new Color(0.1f, 0.08f, 0.06f), 0.12f, 0.8f, 0.2f, 2f);
                    emission.rateOverTime = 10f;
                    shape.radius = 0.35f;
                    break;
                case EffectKind.SmokeColumn:
                    Configure(main, new Color(0.1f, 0.1f, 0.11f, 0.6f), new Color(0.2f, 0.2f, 0.2f, 0.4f), 1.4f, 3f, 1.2f, -0.1f);
                    emission.rateOverTime = 6f;
                    shape.radius = 0.8f;
                    break;
                case EffectKind.GoldSparkleLoop:
                    Configure(main, Palette.Gold, new Color(1f, 1f, 0.7f), 0.1f, 1.2f, 0.6f, -0.2f);
                    emission.rateOverTime = 14f;
                    shape.radius = 0.6f;
                    break;
                case EffectKind.CursedWisps:
                    Configure(main, Palette.Cursed, new Color(0.1f, 0.6f, 0.3f), 0.25f, 2f, 0.4f, -0.15f);
                    emission.rateOverTime = 10f;
                    shape.radius = 1f;
                    break;
                case EffectKind.MoonMotes:
                    Configure(main, Palette.Moonstone, Color.white, 0.12f, 3f, 0.5f, -0.05f);
                    emission.rateOverTime = 18f;
                    shape.radius = 2.5f;
                    break;
                case EffectKind.GroundFog:
                    Configure(main, new Color(0.45f, 0.48f, 0.55f, 0.12f), new Color(0.35f, 0.38f, 0.45f, 0.08f), 9f, 14f, 0.25f, 0f);
                    emission.rateOverTime = 4f;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(60f, 0.5f, 60f);
                    main.maxParticles = 80;
                    main.prewarm = true;
                    main.playOnAwake = true;
                    break;
                case EffectKind.Fireflies:
                    Configure(main, new Color(0.7f, 1f, 0.6f), new Color(0.4f, 0.9f, 0.9f), 0.06f, 5f, 0.25f, 0f);
                    emission.rateOverTime = 6f;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(70f, 3f, 70f);
                    main.prewarm = true;
                    main.playOnAwake = true;
                    break;
                default:
                    Configure(main, Palette.Ember, new Color(1f, 0.8f, 0.3f), 0.06f, 1.5f, 0.6f, -0.3f);
                    emission.rateOverTime = 8f;
                    shape.radius = 0.3f;
                    break;
            }

            FadeAndShrink(system, kind == EffectKind.SmokeColumn || kind == EffectKind.GroundFog);
            if (main.playOnAwake) system.Play();
            return system;
        }

        private static void Configure(ParticleSystem.MainModule main, Color a, Color b, float size, float lifetime, float speed, float gravity)
        {
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime * 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.gravityModifier = gravity;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 200;
        }

        // ---- Building blocks --------------------------------------------------------------------

        private static ParticleSystem CreateSystem(string name, Transform parent, int layer, Material material)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = material == VisualFactory.Assets.particleAlpha ? 10f : 0f;
            return system;
        }

        /// <summary>A sub-layer that starts and stops with its parent system.</summary>
        private static ParticleSystem Child(string name, ParticleSystem parent, Material material)
        {
            var child = CreateSystem(name, parent.transform, parent.gameObject.layer, material);
            var main = child.main;
            var parentMain = parent.main;
            main.loop = true;
            main.playOnAwake = parentMain.playOnAwake;
            main.simulationSpace = parentMain.simulationSpace;
            main.maxParticles = 80;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            return child;
        }

        private static void SetRate(this ParticleSystem.EmissionModule emission, float rate) => emission.rateOverTime = rate;

        private static void FadeAndShrink(ParticleSystem system, bool grow, bool applySize = true)
        {
            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            if (!applySize) return;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, grow
                ? new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f))
                : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
        }

        // ---- Materials --------------------------------------------------------------------------

        /// <summary>Spectral translucent material for blueprints of ordered towers.</summary>
        public static Material GhostMaterial
        {
            get
            {
                if (ghost != null) return ghost;
                ghost = new Material(VisualFactory.Assets.unlitAdditive) { name = "Blueprint" };
                ghost.SetColor("_BaseColor", new Color(0.45f, 0.75f, 1f, 0.5f));
                ghost.SetFloat("_FresnelStrength", 2.5f);
                ghost.SetFloat("_FresnelPower", 1.5f);
                ghost.SetFloat("_PulseSpeed", 3f);
                ghost.SetFloat("_PulseAmount", 0.5f);
                return ghost;
            }
        }

        /// <summary>A soft vertical light column used for beacons and pings.</summary>
        public static Material BeaconMaterial(Color color)
        {
            if (Beacons.TryGetValue(color, out var material) && material != null) return material;
            material = new Material(VisualFactory.Assets.unlitAdditive) { name = "Beacon" };
            material.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.35f));
            material.SetFloat("_FresnelStrength", 1.6f);
            material.SetFloat("_FresnelPower", 1.2f);
            material.SetFloat("_PulseSpeed", 2f);
            material.SetFloat("_PulseAmount", 0.35f);
            material.SetFloat("_Cull", 0f);
            Beacons[color] = material;
            return material;
        }
    }
}
