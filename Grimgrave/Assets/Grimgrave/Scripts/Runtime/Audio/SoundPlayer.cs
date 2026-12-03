using System;
using System.Collections.Generic;
using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Audio
{
    /// <summary>
    /// Plays synthesised sounds through a pool of audio sources. Field sounds play where they happen for the
    /// trooper; for the commander, important ones play quietly from the matching spot on the tabletop map.
    /// </summary>
    public static class SoundPlayer
    {
        private const int PoolSize = 28;
        private const int MaxConcurrentPerSound = 4;

        private static readonly List<AudioSource> Sources = new List<AudioSource>();
        private static readonly Dictionary<AudioSource, SoundId> Playing = new Dictionary<AudioSource, SoundId>();
        private static Transform root;
        private static int nextSource;
        private static bool listeningForVolume;

        /// <summary>Raised whenever a one-shot sound starts, so tools (such as trailer capture) can observe the mix.</summary>
        public static event Action<AudioSource> Played;

        /// <summary>Set by the commander so field positions can be projected onto the map.</summary>
        public static Func<Vector3, Vector3> FieldToMap { get; set; }

        private static bool EnsurePool()
        {
            if (root != null) return true;
            Sources.Clear();
            Playing.Clear();
            root = new GameObject("Sound Pool").transform;
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Voice");
                go.transform.SetParent(root, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.dopplerLevel = 0f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                Sources.Add(source);
            }
            AudioListener.volume = GameSettings.Volume;
            if (!listeningForVolume)
            {
                listeningForVolume = true;
                GameSettings.Changed += () => AudioListener.volume = GameSettings.Volume;
            }
            return true;
        }

        /// <summary>A sound that happens on the battlefield.</summary>
        public static AudioSource PlayField(SoundId id, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (Game.LocalRole == PlayerRole.Trooper)
                return Play(id, position, volume, pitch, 3f, 60f);
            if (FieldToMap != null && SoundLibrary.IsMapAudible(id))
                return Play(id, FieldToMap(position), volume * 0.35f, pitch * 1.15f, 0.25f, 4f);
            return null;
        }

        /// <summary>A sound in the local player's own space (their hands, room or menus).</summary>
        public static AudioSource PlayAt(SoundId id, Vector3 position, float volume = 1f, float pitch = 1f) =>
            Play(id, position, volume, pitch, 0.5f, 12f);

        /// <summary>A non-positional sound heard equally everywhere.</summary>
        public static AudioSource PlayGlobal(SoundId id, float volume = 1f, float pitch = 1f) =>
            Play(id, null, volume, pitch, 1f, 1f);

        private static AudioSource Play(SoundId id, Vector3? position, float volume, float pitch, float minDistance, float maxDistance)
        {
            if (!EnsurePool()) return null;
            if (CountPlaying(id) >= MaxConcurrentPerSound) return null;

            var source = NextFreeSource();
            source.clip = SoundLibrary.Get(id);
            source.loop = false;
            source.volume = volume;
            source.pitch = pitch * UnityEngine.Random.Range(0.94f, 1.06f);
            source.spatialBlend = position.HasValue ? 1f : 0f;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.transform.position = position ?? Vector3.zero;
            source.Play();
            Playing[source] = id;
            Played?.Invoke(source);
            return source;
        }

        private static int CountPlaying(SoundId id)
        {
            int count = 0;
            foreach (var pair in Playing)
                if (pair.Value == id && pair.Key != null && pair.Key.isPlaying) count++;
            return count;
        }

        private static AudioSource NextFreeSource()
        {
            for (int i = 0; i < Sources.Count; i++)
            {
                var candidate = Sources[(nextSource + i) % Sources.Count];
                if (!candidate.isPlaying)
                {
                    nextSource = (nextSource + i + 1) % Sources.Count;
                    return candidate;
                }
            }
            var stolen = Sources[nextSource];
            nextSource = (nextSource + 1) % Sources.Count;
            stolen.Stop();
            return stolen;
        }

        /// <summary>Creates a dedicated looping source attached to <paramref name="parent"/>.</summary>
        public static AudioSource CreateLoop(SoundId id, Transform parent, float volume, float minDistance = 1f,
            float maxDistance = 20f, bool spatial = true)
        {
            EnsurePool();
            var go = new GameObject($"{id} Loop");
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = SoundLibrary.Get(id);
            source.loop = true;
            source.volume = volume;
            source.spatialBlend = spatial ? 1f : 0f;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.dopplerLevel = 0f;
            source.playOnAwake = false;
            return source;
        }
    }
}
