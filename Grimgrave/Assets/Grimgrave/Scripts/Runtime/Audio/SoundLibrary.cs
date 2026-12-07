using System;
using System.Collections.Generic;
using UnityEngine;

namespace Grimgrave.Audio
{
    public enum SoundId
    {
        // Interface
        UIClick,
        UIHover,
        Ping,
        // Alarms and ambience
        Bell,
        Horn,
        GameOver,
        Wind,
        Crow,
        Fireplace,
        // Economy and construction
        Coins,
        Construct,
        BuildComplete,
        TowerStartup,
        TowerCollapse,
        PiecePickup,
        PieceDrop,
        Anvil,
        Pickaxe,
        // Towers
        BowRelease,
        ArrowHit,
        CatapultThrow,
        TarSplat,
        TarIgnite,
        FireBurst,
        FireLoop,
        HolyHum,
        BallistaFire,
        StakeHit,
        // Trooper
        SwordSwing,
        SwordHit,
        BowDraw,
        CrossbowShot,
        Throw,
        HolySplash,
        Heal,
        WeaponEquip,
        Teleport,
        TeleportDenied,
        PlayerHurt,
        PlayerDeath,
        Respawn,
        // Enemies
        EnemyAttack,
        EnemyDeath,
        ShamblerGroan,
        GigaRoar,
        WraithWail,
        HollowClank,
        SpiderSkitter,
        GargoyleScreech,
        // Events
        ChestAppear,
        ChestOpen,
        StoneBreak,
        TombstoneRise,
        RatSqueak,
        GlassShatter,
        IdolHum,
        GigaStomp
    }

    /// <summary>
    /// Synthesises every sound in the game once, at startup. There is no music; the soundscape is wind, crows,
    /// bells and the clamour of the dead.
    /// </summary>
    public static class SoundLibrary
    {
        private static Dictionary<SoundId, AudioClip> clips;

        /// <summary>Sounds the commander hears coming from the miniature map. Everything else stays on the field.</summary>
        private static readonly HashSet<SoundId> MapAudible = new HashSet<SoundId>
        {
            SoundId.Horn, SoundId.Coins, SoundId.BuildComplete, SoundId.TowerStartup, SoundId.TowerCollapse,
            SoundId.PieceDrop, SoundId.ChestAppear, SoundId.ChestOpen, SoundId.StoneBreak, SoundId.TombstoneRise,
            SoundId.RatSqueak, SoundId.GlassShatter, SoundId.IdolHum
        };

        public static bool IsMapAudible(SoundId id) => MapAudible.Contains(id);

        public static AudioClip Get(SoundId id)
        {
            EnsureGenerated();
            return clips.TryGetValue(id, out var clip) ? clip : null;
        }

        public static void EnsureGenerated()
        {
            if (clips != null) return;
            clips = new Dictionary<SoundId, AudioClip>();
            var synth = new Synth(1337);
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                float[] buffer = Generate(id, synth);
                Synth.Normalize(buffer, Peak(id));
                clips[id] = Synth.ToClip(id.ToString(), buffer);
            }
        }

        private static float Peak(SoundId id)
        {
            switch (id)
            {
                case SoundId.UIHover: return 0.3f;
                case SoundId.Wind: return 0.5f;
                case SoundId.Fireplace: return 0.5f;
                case SoundId.WeaponEquip: return 0.55f;
                case SoundId.BowRelease: return 0.7f;
                case SoundId.BowDraw: return 0.5f;
                default: return 0.9f;
            }
        }

        private static float[] Generate(SoundId id, Synth s)
        {
            float[] b;
            switch (id)
            {
                case SoundId.UIClick:
                    b = s.Buffer(0.08f);
                    s.Sine(b, 1500, 1100, 0.6f, 60f);
                    s.NoiseBurst(b, 0.4f, 120f);
                    Synth.Filter(b, 2500, 2500, 1, 0.5f);
                    return b;

                case SoundId.UIHover:
                    b = s.Buffer(0.03f);
                    s.Sine(b, 2400, 2400, 0.5f, 150f);
                    return b;

                case SoundId.Ping:
                    b = s.Buffer(1.2f);
                    s.Sine(b, 1320, 1320, 0.6f, 4f);
                    s.Sine(b, 1760, 1760, 0.5f, 4f, 0.12f);
                    Synth.Reverb(b, 0.35f);
                    return b;

                case SoundId.Bell:
                    b = s.Buffer(4.5f);
                    s.Bell(b, 196f, 1f, 0f, 3.5f);
                    s.NoiseBurst(b, 0.2f, 200f);
                    Synth.Reverb(b, 0.45f, 1.6f);
                    return b;

                case SoundId.GameOver:
                    b = s.Buffer(6f);
                    s.Bell(b, 98f, 1f, 0f, 5f);
                    s.Bell(b, 98f, 0.7f, 2.4f, 3f);
                    s.Saw(b, 49f, 46f, 0.12f, 0.4f);
                    Synth.Filter(b, 1800, 900, 0, 0.3f);
                    Synth.Reverb(b, 0.5f, 1.8f);
                    return b;

                case SoundId.Horn:
                    b = s.Buffer(2.2f);
                    s.Saw(b, 98f, 96f, 0.5f, 0.6f, 0f, -1f, 5f, 0.01f);
                    s.Saw(b, 147.5f, 145f, 0.35f, 0.6f, 0f, -1f, 5.3f, 0.01f);
                    s.NoiseBurst(b, 0.08f, 1f, 0f, -1f, 0.2f);
                    Synth.Filter(b, 500, 900, 0, 0.5f);
                    Synth.Fade(b, 0.25f, 0.5f);
                    Synth.Reverb(b, 0.4f, 1.5f);
                    return b;

                case SoundId.Wind:
                    b = s.Buffer(6.5f);
                    s.NoiseBurst(b, 1f, 0f);
                    Synth.Filter(b, 300, 300, 1, 0.75f);
                    Synth.Tremolo(b, 0.17f, 0.7f);
                    Synth.Fade(b, 0.4f, 0.4f);
                    return Synth.MakeLoop(b, 1.5f);

                case SoundId.Crow:
                    b = s.Buffer(0.9f);
                    s.Saw(b, 620, 540, 0.6f, 6f, 0f, 0.28f, 40f, 0.06f);
                    s.Saw(b, 600, 520, 0.6f, 6f, 0.4f, 0.3f, 38f, 0.06f);
                    Synth.Filter(b, 1400, 1400, 1, 0.7f);
                    Synth.Reverb(b, 0.4f, 1.4f);
                    return b;

                case SoundId.Fireplace:
                case SoundId.FireLoop:
                    b = s.Buffer(3.5f);
                    s.NoiseBurst(b, 0.6f, 0f);
                    Synth.Filter(b, id == SoundId.FireLoop ? 900 : 500, id == SoundId.FireLoop ? 900 : 500, 0, 0.3f);
                    for (int i = 0; i < 40; i++) s.NoiseBurst(b, s.Range(0.3f, 0.9f), 300f, s.Range(0f, 3.4f), 0.03f);
                    Synth.Tremolo(b, 3.1f, 0.3f);
                    return Synth.MakeLoop(b, 0.5f);

                case SoundId.Coins:
                    b = s.Buffer(0.6f);
                    s.Glints(b, 7, 3000, 5500, 0.3f, 0.35f);
                    return b;

                case SoundId.Construct:
                    b = s.Buffer(0.15f);
                    s.Sine(b, 220, 150, 0.7f, 35f);
                    s.NoiseBurst(b, 0.5f, 60f);
                    Synth.Filter(b, 1200, 1200, 1, 0.5f);
                    return b;

                case SoundId.BuildComplete:
                    b = s.Buffer(1.4f);
                    s.Sine(b, 90, 55, 0.9f, 7f);
                    s.NoiseBurst(b, 0.6f, 14f);
                    Synth.Filter(b, 700, 300, 0, 0.3f);
                    s.Sine(b, 880, 880, 0.3f, 4f, 0.08f);
                    s.Sine(b, 1320, 1320, 0.25f, 4f, 0.16f);
                    Synth.Reverb(b, 0.3f);
                    return b;

                case SoundId.TowerStartup:
                    b = s.Buffer(0.8f);
                    s.NoiseBurst(b, 0.5f, 2f, 0f, -1f, 0.4f);
                    Synth.Filter(b, 300, 2500, 1, 0.6f);
                    s.Sine(b, 440, 660, 0.3f, 3f, 0.45f);
                    return b;

                case SoundId.TowerCollapse:
                    b = s.Buffer(3f);
                    s.NoiseBurst(b, 1f, 1.1f);
                    for (int i = 0; i < 25; i++) s.NoiseBurst(b, s.Range(0.4f, 1f), 40f, s.Range(0f, 2f), 0.08f);
                    Synth.Filter(b, 700, 180, 0, 0.4f);
                    Synth.Reverb(b, 0.3f, 1.3f);
                    return b;

                case SoundId.PiecePickup:
                case SoundId.PieceDrop:
                    b = s.Buffer(0.12f);
                    float body = id == SoundId.PieceDrop ? 320 : 520;
                    s.Sine(b, body, body * 0.8f, 0.6f, 50f);
                    s.NoiseBurst(b, 0.7f, 90f);
                    Synth.Filter(b, id == SoundId.PieceDrop ? 1000 : 1600, 900, 1, 0.55f);
                    return b;

                case SoundId.Anvil:
                    b = s.Buffer(0.9f);
                    s.Sine(b, 810, 810, 0.5f, 6f);
                    s.Sine(b, 1270, 1270, 0.4f, 8f);
                    s.Sine(b, 2130, 2130, 0.3f, 10f);
                    s.NoiseBurst(b, 0.4f, 80f);
                    return b;

                case SoundId.Pickaxe:
                    b = s.Buffer(0.2f);
                    s.NoiseBurst(b, 0.8f, 50f);
                    Synth.Filter(b, 2200, 2200, 1, 0.6f);
                    s.Sine(b, 380, 300, 0.4f, 40f);
                    return b;

                case SoundId.BowRelease:
                    // A soft "thwip": a short swish of air sweeping down, the string's dull thump, and only a
                    // trace of twang (the old long, buzzing pluck grated when towers fired all game).
                    b = s.Buffer(0.3f);
                    s.NoiseBurst(b, 0.8f, 30f, 0f, 0.18f, 0.003f);
                    Synth.Filter(b, 2600, 500, 1, 0.45f);
                    s.Sine(b, 120, 85, 0.55f, 24f);
                    s.Pluck(b, 196f, 0.1f, 0.95f);
                    Synth.Filter(b, 3200, 1800, 0, 0.3f);
                    Synth.Fade(b, 0.002f, 0.06f);
                    return b;

                case SoundId.ArrowHit:
                    b = s.Buffer(0.18f);
                    s.Sine(b, 170, 90, 0.8f, 35f);
                    s.NoiseBurst(b, 0.5f, 70f);
                    Synth.Filter(b, 1500, 600, 0, 0.4f);
                    return b;

                case SoundId.CatapultThrow:
                    b = s.Buffer(0.7f);
                    s.NoiseBurst(b, 0.5f, 5f, 0f, -1f, 0.08f);
                    Synth.Filter(b, 300, 1200, 1, 0.6f);
                    s.Sine(b, 120, 60, 0.6f, 12f);
                    return b;

                case SoundId.TarSplat:
                    b = s.Buffer(0.6f);
                    s.NoiseBurst(b, 0.9f, 9f);
                    Synth.Filter(b, 600, 250, 0, 0.75f);
                    Synth.Tremolo(b, 26f, 0.6f);
                    for (int i = 0; i < 4; i++) s.Sine(b, 200, 600, 0.2f, 40f, s.Range(0.05f, 0.4f), 0.06f);
                    return b;

                case SoundId.TarIgnite:
                case SoundId.FireBurst:
                    b = s.Buffer(id == SoundId.TarIgnite ? 1f : 0.7f);
                    s.NoiseBurst(b, 1f, id == SoundId.TarIgnite ? 3f : 5f, 0f, -1f, 0.03f);
                    Synth.Filter(b, 200, 1600, 1, 0.5f);
                    for (int i = 0; i < 12; i++) s.NoiseBurst(b, 0.5f, 300f, s.Range(0f, 0.6f), 0.02f);
                    if (id == SoundId.TarIgnite) s.Sine(b, 70, 40, 0.7f, 4f);
                    return b;

                case SoundId.HolyHum:
                    b = s.Buffer(1.6f);
                    s.Sine(b, 523, 523, 0.3f, 1f, 0f, -1f, 5f, 0.004f);
                    s.Sine(b, 659, 659, 0.25f, 1f, 0f, -1f, 5.5f, 0.004f);
                    s.Sine(b, 784, 784, 0.2f, 1f, 0f, -1f, 6f, 0.004f);
                    Synth.Fade(b, 0.4f, 0.6f);
                    Synth.Reverb(b, 0.4f);
                    return b;

                case SoundId.BallistaFire:
                    b = s.Buffer(0.9f);
                    s.Pluck(b, 55f, 0.8f, 0.985f);
                    s.Sine(b, 90, 45, 0.8f, 10f);
                    s.NoiseBurst(b, 0.4f, 8f, 0.02f);
                    Synth.Filter(b, 1800, 600, 0, 0.4f);
                    return b;

                case SoundId.StakeHit:
                    b = s.Buffer(0.4f);
                    s.Sine(b, 110, 50, 1f, 14f);
                    s.NoiseBurst(b, 0.7f, 30f);
                    Synth.Filter(b, 1100, 400, 0, 0.5f);
                    return b;

                case SoundId.SwordSwing:
                case SoundId.Throw:
                    b = s.Buffer(id == SoundId.Throw ? 0.25f : 0.35f);
                    s.NoiseBurst(b, 0.8f, 3f, 0f, -1f, 0.06f);
                    Synth.Fade(b, 0.05f, 0.18f);
                    Synth.Filter(b, 400, 1600, 1, 0.75f);
                    return b;

                case SoundId.SwordHit:
                    b = s.Buffer(0.35f);
                    s.NoiseBurst(b, 1f, 30f);
                    Synth.Filter(b, 3000, 1200, 1, 0.4f);
                    s.Sine(b, 200, 120, 0.7f, 25f);
                    s.Sine(b, 2400, 2350, 0.15f, 12f);
                    return b;

                case SoundId.BowDraw:
                    // A gentle creak of wood and string, low and soft.
                    b = s.Buffer(0.6f);
                    for (int i = 0; i < 14; i++) s.NoiseBurst(b, s.Range(0.15f, 0.35f), 260f, 0.03f + i * 0.035f, 0.015f);
                    Synth.Filter(b, 500, 800, 1, 0.55f);
                    Synth.Fade(b, 0.05f, 0.15f);
                    return b;

                case SoundId.CrossbowShot:
                    b = s.Buffer(0.4f);
                    s.NoiseBurst(b, 1f, 60f);
                    s.Pluck(b, 180f, 0.6f, 0.98f);
                    Synth.Filter(b, 3000, 900, 0, 0.4f);
                    return b;

                case SoundId.HolySplash:
                    b = s.Buffer(1.2f);
                    s.Glints(b, 10, 2500, 6000, 0.15f, 0.3f);
                    s.NoiseBurst(b, 0.4f, 25f);
                    s.Sine(b, 784, 784, 0.2f, 2f, 0.05f);
                    s.Sine(b, 1046, 1046, 0.2f, 2f, 0.1f);
                    Synth.Reverb(b, 0.35f);
                    return b;

                case SoundId.Heal:
                case SoundId.Respawn:
                    b = s.Buffer(id == SoundId.Respawn ? 2f : 1f);
                    s.Sine(b, 523, 523, 0.3f, 1.5f, 0f);
                    s.Sine(b, 659, 659, 0.3f, 1.5f, 0.1f);
                    s.Sine(b, 784, 784, 0.3f, 1.5f, 0.2f);
                    s.Sine(b, 1046, 1046, 0.25f, 1.5f, 0.3f);
                    Synth.Reverb(b, 0.45f, 1.3f);
                    return b;

                case SoundId.WeaponEquip:
                    // Leather and steel: a warm scrape and the grip's soft thump, with a faint ring of metal. The
                    // old version (high-passed hiss with a whine on top) sounded like the audio glitching.
                    b = s.Buffer(0.32f);
                    s.NoiseBurst(b, 0.7f, 16f, 0f, 0.22f, 0.04f);
                    Synth.Filter(b, 1400, 700, 1, 0.35f);
                    s.Sine(b, 150, 110, 0.5f, 28f);
                    s.Sine(b, 2350, 2340, 0.08f, 26f, 0.05f);
                    s.Sine(b, 3520, 3500, 0.04f, 34f, 0.05f);
                    Synth.Fade(b, 0.004f, 0.05f);
                    return b;

                case SoundId.Teleport:
                    b = s.Buffer(0.7f);
                    s.NoiseBurst(b, 0.7f, 5f, 0f, -1f, 0.05f);
                    Synth.Filter(b, 2400, 300, 1, 0.7f);
                    s.Sine(b, 900, 1500, 0.2f, 5f);
                    return b;

                case SoundId.TeleportDenied:
                    b = s.Buffer(0.18f);
                    s.Saw(b, 110, 100, 0.5f, 10f);
                    Synth.Filter(b, 600, 600, 0, 0.3f);
                    return b;

                case SoundId.PlayerHurt:
                    b = s.Buffer(0.35f);
                    s.Saw(b, 160, 110, 0.7f, 8f);
                    Synth.Filter(b, 750, 600, 1, 0.65f);
                    s.Sine(b, 90, 60, 0.6f, 20f);
                    return b;

                case SoundId.PlayerDeath:
                    b = s.Buffer(2.5f);
                    s.Sine(b, 60, 50, 1f, 6f, 0f, 0.3f);
                    s.Sine(b, 60, 50, 0.8f, 6f, 0.35f, 0.3f);
                    s.Saw(b, 110, 55, 0.3f, 1f, 0.2f);
                    Synth.Filter(b, 900, 200, 0, 0.4f);
                    Synth.Reverb(b, 0.5f, 1.5f);
                    return b;

                case SoundId.EnemyAttack:
                    b = s.Buffer(0.15f);
                    s.NoiseBurst(b, 0.8f, 35f);
                    Synth.Filter(b, 900, 400, 0, 0.5f);
                    s.Sine(b, 130, 80, 0.5f, 30f);
                    return b;

                case SoundId.EnemyDeath:
                    b = s.Buffer(0.8f);
                    s.Saw(b, 140, 70, 0.6f, 4f, 0f, -1f, 9f, 0.03f);
                    Synth.Filter(b, 900, 400, 1, 0.6f);
                    s.NoiseBurst(b, 0.3f, 8f);
                    return b;

                case SoundId.ShamblerGroan:
                case SoundId.GigaRoar:
                    bool giga = id == SoundId.GigaRoar;
                    b = s.Buffer(giga ? 1.6f : 1.2f);
                    s.Saw(b, giga ? 58 : 100, giga ? 48 : 85, 0.7f, 1.2f, 0f, -1f, giga ? 7f : 4f, 0.04f);
                    s.NoiseBurst(b, giga ? 0.4f : 0.15f, 1.5f, 0f, -1f, 0.15f);
                    Synth.Filter(b, giga ? 500 : 700, giga ? 350 : 450, 1, 0.65f);
                    Synth.Fade(b, 0.15f, 0.35f);
                    return b;

                case SoundId.WraithWail:
                    b = s.Buffer(1.5f);
                    s.Sine(b, 620, 480, 0.6f, 0.8f, 0f, -1f, 6f, 0.03f);
                    s.Sine(b, 930, 720, 0.25f, 1f, 0f, -1f, 6f, 0.03f);
                    s.NoiseBurst(b, 0.2f, 1f, 0f, -1f, 0.3f);
                    Synth.Fade(b, 0.3f, 0.5f);
                    Synth.Reverb(b, 0.5f, 1.4f);
                    return b;

                case SoundId.HollowClank:
                    b = s.Buffer(0.4f);
                    s.Sine(b, 520, 520, 0.4f, 14f);
                    s.Sine(b, 1340, 1340, 0.3f, 18f);
                    s.NoiseBurst(b, 0.5f, 60f);
                    return b;

                case SoundId.SpiderSkitter:
                    b = s.Buffer(0.6f);
                    for (int i = 0; i < 26; i++) s.NoiseBurst(b, s.Range(0.3f, 0.8f), 500f, s.Range(0f, 0.55f), 0.01f);
                    Synth.Filter(b, 3500, 3500, 1, 0.5f);
                    return b;

                case SoundId.GargoyleScreech:
                    b = s.Buffer(0.8f);
                    s.Saw(b, 900, 520, 0.6f, 3f, 0f, -1f, 30f, 0.05f);
                    s.NoiseBurst(b, 0.4f, 3f);
                    Synth.Filter(b, 1800, 1100, 1, 0.6f);
                    return b;

                case SoundId.ChestAppear:
                    b = s.Buffer(1.2f);
                    for (int i = 0; i < 6; i++) s.Sine(b, 784 * Mathf.Pow(1.122f, i), 784 * Mathf.Pow(1.122f, i), 0.3f, 6f, i * 0.07f, 0.6f);
                    Synth.Reverb(b, 0.4f);
                    return b;

                case SoundId.ChestOpen:
                    b = s.Buffer(1f);
                    for (int i = 0; i < 18; i++) s.NoiseBurst(b, s.Range(0.2f, 0.5f), 250f, i * 0.012f, 0.012f);
                    Synth.Filter(b, 600, 900, 1, 0.7f);
                    s.Glints(b, 12, 3000, 6000, 0.5f, 0.3f, 0.2f);
                    return b;

                case SoundId.StoneBreak:
                    b = s.Buffer(0.9f);
                    s.NoiseBurst(b, 1f, 12f);
                    for (int i = 0; i < 10; i++) s.NoiseBurst(b, 0.6f, 60f, s.Range(0.05f, 0.5f), 0.05f);
                    Synth.Filter(b, 2500, 500, 0, 0.4f);
                    s.Sine(b, 80, 50, 0.6f, 6f);
                    return b;

                case SoundId.TombstoneRise:
                    b = s.Buffer(1.8f);
                    s.NoiseBurst(b, 0.8f, 1.2f, 0f, -1f, 0.2f);
                    Synth.Filter(b, 250, 180, 0, 0.6f);
                    Synth.Tremolo(b, 11f, 0.6f);
                    s.Sine(b, 98, 82, 0.35f, 1f, 0f, -1f, 3f, 0.02f);
                    Synth.Reverb(b, 0.4f, 1.4f);
                    return b;

                case SoundId.RatSqueak:
                    b = s.Buffer(0.25f);
                    s.Sine(b, 2600, 3500, 0.6f, 12f, 0f, 0.14f, 30f, 0.05f);
                    s.Sine(b, 3000, 2600, 0.4f, 12f, 0.1f, 0.1f, 30f, 0.05f);
                    return b;

                case SoundId.GlassShatter:
                    b = s.Buffer(1f);
                    s.NoiseBurst(b, 0.8f, 20f);
                    Synth.Filter(b, 4000, 4000, 2, 0.4f);
                    s.Glints(b, 18, 3500, 7500, 0.4f, 0.3f);
                    return b;

                case SoundId.GigaStomp:
                    b = s.Buffer(0.6f);
                    s.Sine(b, 70, 34, 0.9f, 9f);
                    s.NoiseBurst(b, 0.5f, 22f);
                    Synth.Filter(b, 420, 160, 0, 0.5f);
                    return b;

                default: // IdolHum
                    b = s.Buffer(3f);
                    s.Sine(b, 110, 110, 0.5f, 0.3f);
                    s.Sine(b, 116.5f, 116.5f, 0.5f, 0.3f);
                    s.Sine(b, 1650, 1700, 0.08f, 0.6f, 0f, -1f, 7f, 0.01f);
                    Synth.Fade(b, 0.5f, 0.8f);
                    Synth.Reverb(b, 0.5f, 1.6f);
                    return b;
            }
        }
    }
}
