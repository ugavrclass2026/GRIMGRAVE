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
        Flame,
        CandleFlame,
        GroundFog,
        Fireflies
    }

    /// <summary>
    /// Particle effects. One shared system per burst type emits on demand anywhere in the world; looping effects
    /// get their own system attached to an object.
    /// </summary>
    public static class Effects
    {
        private static readonly Dictionary<EffectKind, ParticleSystem> BurstSystems = new Dictionary<EffectKind, ParticleSystem>();
        private static Transform root;
        private static Material ghost;
        private static readonly Dictionary<Color, Material> Beacons = new Dictionary<Color, Material>();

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
                case EffectKind.FireBurst: return new Style { ColorA = new Color(1f, 0.6f, 0.2f), ColorB = new Color(1f, 0.25f, 0.05f), Size = 0.6f, Lifetime = 0.6f, Speed = 2.5f, Gravity = -0.6f, Spread = 0.4f, Count = 18, Additive = true, Upward = true };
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
                default: return new Style { ColorA = Palette.Ember, ColorB = new Color(1f, 0.8f, 0.3f), Size = 0.08f, Lifetime = 1.2f, Speed = 1.2f, Gravity = -0.5f, Spread = 0.3f, Count = 10, Additive = true, Upward = true };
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

        // ---- Bursts -----------------------------------------------------------------------------

        public static void Burst(EffectKind kind, Vector3 position, float scale = 1f)
        {
            if (Game.LocalRole != PlayerRole.Trooper && Game.Manager != null) return;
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
        }

        private static ParticleSystem GetBurstSystem(EffectKind kind)
        {
            var parent = Root;
            if (BurstSystems.TryGetValue(kind, out var existing) && existing != null) return existing;
            var style = StyleFor(kind);
            var system = CreateSystem(kind.ToString(), parent, Layers.Field, style.Additive);
            var main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = style.Gravity;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            FadeAndShrink(system, kind == EffectKind.Dust || kind == EffectKind.DeathSmoke || kind == EffectKind.PoisonPuff);
            var drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.5f;
            system.Play();
            BurstSystems[kind] = system;
            return system;
        }

        /// <summary>A short cone of flame, used by the scorcher tower.</summary>
        public static void FlameJet(Vector3 origin, Vector3 direction, float length, float duration)
        {
            if (Game.LocalRole != PlayerRole.Trooper) return;
            var system = GetBurstSystem(EffectKind.FireBurst);
            var emit = new ParticleSystem.EmitParams();
            Vector3 forward = direction.normalized;
            for (int i = 0; i < 40; i++)
            {
                Vector3 spread = Vector3.Slerp(forward, Random.onUnitSphere, 0.18f).normalized;
                emit.position = origin;
                emit.velocity = spread * length / Mathf.Max(0.2f, duration) * Random.Range(0.6f, 1.1f);
                emit.startSize = Random.Range(0.4f, 0.9f);
                emit.startLifetime = duration * Random.Range(0.6f, 1f);
                emit.startColor = Color.Lerp(new Color(1f, 0.7f, 0.25f), new Color(1f, 0.25f, 0.05f), Random.value);
                system.Emit(emit, 1);
            }
        }

        /// <summary>An expanding, fading ring on the ground.</summary>
        public static void Ring(Vector3 position, float radius, Color color, float duration)
        {
            if (Game.LocalRole != PlayerRole.Trooper) return;
            var go = VisualFactory.CreateMesh("Ring", ModelLibrary.UnitRing(), Root, VisualFactory.Assets.unlitAdditive, Layers.Field);
            go.transform.position = position;
            go.AddComponent<RingPulse>().Play(radius, color, duration);
        }

        // ---- Attached loops ---------------------------------------------------------------------

        /// <summary>Creates a looping effect under <paramref name="parent"/>. It starts stopped unless it is ambient.</summary>
        public static ParticleSystem CreateAttached(EffectKind kind, Transform parent, Vector3 localPosition, int layer = Layers.Field)
        {
            bool additive = kind != EffectKind.TarDrip && kind != EffectKind.SmokeColumn && kind != EffectKind.GroundFog;
            var system = CreateSystem(kind.ToString(), parent, layer, additive);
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
                case EffectKind.BurnFlames:
                    Configure(main, new Color(1f, 0.6f, 0.2f), new Color(1f, 0.25f, 0.05f), 0.35f, 0.5f, 1f, -0.5f);
                    emission.rateOverTime = 24f;
                    shape.radius = 0.3f;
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
                case EffectKind.Flame:
                    Configure(main, new Color(1f, 0.6f, 0.25f), new Color(1f, 0.3f, 0.05f), 0.25f, 0.6f, 0.6f, -0.6f);
                    emission.rateOverTime = 30f;
                    shape.radius = 0.15f;
                    break;
                case EffectKind.CandleFlame:
                    Configure(main, new Color(1f, 0.75f, 0.4f), new Color(1f, 0.5f, 0.15f), 0.025f, 0.35f, 0.05f, -0.15f);
                    emission.rateOverTime = 14f;
                    shape.radius = 0.003f;
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                    break;
                case EffectKind.GroundFog:
                    Configure(main, new Color(0.45f, 0.48f, 0.55f, 0.12f), new Color(0.35f, 0.38f, 0.45f, 0.08f), 9f, 14f, 0.25f, 0f);
                    emission.rateOverTime = 4f;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(60f, 0.5f, 60f);
                    main.maxParticles = 80;
                    main.prewarm = true;
                    break;
                case EffectKind.Fireflies:
                    Configure(main, new Color(0.7f, 1f, 0.6f), new Color(0.4f, 0.9f, 0.9f), 0.06f, 5f, 0.25f, 0f);
                    emission.rateOverTime = 6f;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(70f, 3f, 70f);
                    main.prewarm = true;
                    break;
                default:
                    Configure(main, Palette.Ember, new Color(1f, 0.8f, 0.3f), 0.06f, 1.5f, 0.6f, -0.3f);
                    emission.rateOverTime = 8f;
                    shape.radius = 0.3f;
                    break;
            }

            FadeAndShrink(system, kind == EffectKind.SmokeColumn || kind == EffectKind.GroundFog);
            if (kind == EffectKind.GroundFog || kind == EffectKind.Fireflies || kind == EffectKind.CandleFlame) system.Play();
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

        /// <summary>The flamethrower's stream: a forward cone attached to the nozzle.</summary>
        public static ParticleSystem CreateFlameStream(Transform parent, Vector3 localPosition, float length)
        {
            var system = CreateSystem("Flame Stream", parent, 0, true);
            system.transform.localPosition = localPosition;
            var main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            Configure(main, new Color(1f, 0.65f, 0.25f), new Color(1f, 0.25f, 0.05f), 0.35f, 0.4f, length / 0.4f, -0.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(length / 0.45f, length / 0.3f);
            var emission = system.emission;
            emission.rateOverTime = 70f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.02f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(1f, 1.6f)));
            FadeAndShrink(system, false, false);
            return system;
        }

        private static ParticleSystem CreateSystem(string name, Transform parent, int layer, bool additive)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = additive ? VisualFactory.Assets.particleAdditive : VisualFactory.Assets.particleAlpha;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = additive ? 0f : 10f;
            return system;
        }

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

    /// <summary>Expands and fades a ring once, then removes it.</summary>
    public sealed class RingPulse : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private float radius;
        private float duration;
        private float age;
        private Color color;
        private MaterialPropertyBlock block;
        private MeshRenderer meshRenderer;

        public void Play(float targetRadius, Color tint, float seconds)
        {
            radius = targetRadius;
            duration = seconds;
            color = tint;
            block = new MaterialPropertyBlock();
            meshRenderer = GetComponent<MeshRenderer>();
            Update();
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            transform.localScale = Vector3.one * Mathf.Lerp(radius * 0.2f, radius, Mathf.Sqrt(t));
            block.SetColor(ColorId, new Color(color.r, color.g, color.b, (1f - t) * 0.8f));
            meshRenderer.SetPropertyBlock(block);
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
