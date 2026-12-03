using System.Collections.Generic;
using Grimgrave.Audio;
using UnityEngine;

namespace Grimgrave.Trailer
{
    /// <summary>
    /// Records every sound the game plays during a shot (which clip, when, where, how loud) once per footage
    /// frame, then mixes them offline into a stereo track heard from the trailer camera. This keeps sound locked
    /// to the 60 fps footage however fast or slowly the editor actually renders.
    /// </summary>
    public sealed class AudioTracker
    {
        public const int SampleRate = 48000;

        private sealed class Voice
        {
            public AudioClip Clip;
            public int StartFrame;
            public int EndFrame = -1;
            public float ClipOffset;
            public float Pitch;
            public bool Loop;
            public float SpatialBlend;
            public float MinDistance;
            public float MaxDistance;
            public readonly List<Vector3> Positions = new List<Vector3>();
            public readonly List<float> Volumes = new List<float>();
            public float LastTime;
        }

        private readonly Dictionary<AudioSource, Voice> active = new Dictionary<AudioSource, Voice>();
        private readonly List<Voice> finished = new List<Voice>();
        private readonly List<Vector3> listenerPositions = new List<Vector3>();
        private readonly List<Vector3> listenerRights = new List<Vector3>();
        private readonly float pitchScale;
        private int frame;

        /// <param name="timeScale">Game speed; slow motion lowers pitch a little for weight.</param>
        public AudioTracker(float timeScale)
        {
            pitchScale = Mathf.Lerp(1f, Mathf.Clamp(timeScale, 0.3f, 1f), 0.6f);
            SoundPlayer.Played += OnPlayed;
        }

        /// <summary>One-shot sounds are caught the instant they start and always play out in full.</summary>
        private void OnPlayed(AudioSource source)
        {
            var voice = CreateVoice(source);
            voice.Positions.Add(source.transform.position);
            voice.Volumes.Add(source.volume);
            finished.Add(voice);
        }

        private Voice CreateVoice(AudioSource source) => new Voice
        {
            Clip = source.clip,
            StartFrame = frame,
            ClipOffset = 0f,
            Pitch = source.pitch * pitchScale,
            Loop = source.loop,
            SpatialBlend = source.spatialBlend,
            MinDistance = source.minDistance,
            MaxDistance = source.maxDistance
        };

        /// <summary>Samples every playing source. Call once per recorded frame.</summary>
        public void Sample(Transform listener)
        {
            listenerPositions.Add(listener.position);
            listenerRights.Add(listener.right);

            var seen = new HashSet<AudioSource>();
            foreach (var source in Object.FindObjectsByType<AudioSource>())
            {
                // Looping sources (fire, flamethrower) are polled; one-shots arrive through OnPlayed.
                if (source == null || !source.loop || !source.enabled || !source.isPlaying || source.clip == null || source.mute) continue;
                seen.Add(source);
                active.TryGetValue(source, out var voice);
                if (voice == null || voice.Clip != source.clip)
                {
                    if (voice != null) Close(voice);
                    voice = CreateVoice(source);
                    voice.ClipOffset = source.time;
                    active[source] = voice;
                }
                voice.LastTime = source.time;
                voice.Positions.Add(source.transform.position);
                voice.Volumes.Add(source.volume);
            }

            var stopped = new List<AudioSource>();
            foreach (var pair in active)
                if (!seen.Contains(pair.Key)) stopped.Add(pair.Key);
            foreach (var source in stopped)
            {
                Close(active[source]);
                active.Remove(source);
            }
            frame++;
        }

        private void Close(Voice voice)
        {
            voice.EndFrame = frame;
            finished.Add(voice);
        }

        /// <summary>Mixes everything heard into interleaved stereo samples.</summary>
        public float[] Mix(int frameRate)
        {
            SoundPlayer.Played -= OnPlayed;
            foreach (var voice in active.Values) Close(voice);
            active.Clear();

            int totalSamples = Mathf.CeilToInt(frame / (float)frameRate * SampleRate);
            var mix = new float[totalSamples * 2];
            var clipCache = new Dictionary<AudioClip, float[]>();

            foreach (var voice in finished)
            {
                if (!clipCache.TryGetValue(voice.Clip, out var data))
                {
                    data = new float[voice.Clip.samples * voice.Clip.channels];
                    voice.Clip.GetData(data, 0);
                    clipCache[voice.Clip] = data;
                }
                int clipChannels = voice.Clip.channels;
                int clipLength = voice.Clip.samples;
                float step = voice.Clip.frequency / (float)SampleRate * voice.Pitch;
                int first = Mathf.FloorToInt(voice.StartFrame / (float)frameRate * SampleRate);
                int end = voice.Loop
                    ? Mathf.CeilToInt(voice.EndFrame / (float)frameRate * SampleRate)
                    : first + Mathf.CeilToInt((clipLength - voice.ClipOffset * voice.Clip.frequency) / step);
                int last = Mathf.Min(totalSamples, end);
                double position = voice.ClipOffset * voice.Clip.frequency;

                for (int i = first; i < last; i++)
                {
                    if (position >= clipLength)
                    {
                        if (!voice.Loop) break;
                        position -= clipLength;
                    }
                    int index = (int)position;
                    float fraction = (float)(position - index);
                    int next = index + 1 < clipLength ? index + 1 : (voice.Loop ? 0 : index);
                    float sample = Mathf.Lerp(data[index * clipChannels], data[next * clipChannels], fraction);
                    position += step;

                    int footageFrame = Mathf.Min(i * frameRate / SampleRate, frame - 1);
                    int local = Mathf.Clamp(footageFrame - voice.StartFrame, 0, voice.Positions.Count - 1);
                    Gains(voice, voice.Positions[local], voice.Volumes[local], footageFrame, out float left, out float right);
                    mix[i * 2] += sample * left;
                    mix[i * 2 + 1] += sample * right;
                }
            }

            Limit(mix);
            return mix;
        }

        private void Gains(Voice voice, Vector3 sourcePosition, float volume, int footageFrame, out float left, out float right)
        {
            Vector3 listener = listenerPositions[footageFrame];
            Vector3 offset = sourcePosition - listener;
            float distance = offset.magnitude;

            float attenuation = 1f;
            if (distance > voice.MinDistance) attenuation = voice.MinDistance / distance;
            if (distance > voice.MaxDistance) attenuation *= Mathf.Clamp01(1f - (distance - voice.MaxDistance) / voice.MaxDistance);
            float pan = distance > 0.001f ? Vector3.Dot(offset / distance, listenerRights[footageFrame]) : 0f;

            float spatial = voice.SpatialBlend;
            float gain = volume * Mathf.Lerp(1f, attenuation, spatial);
            pan *= spatial * 0.8f;
            float angle = (pan + 1f) * 0.25f * Mathf.PI;
            left = gain * Mathf.Cos(angle) * 1.414f;
            right = gain * Mathf.Sin(angle) * 1.414f;
        }

        /// <summary>Scales the mix down if it would clip, leaving quiet mixes untouched.</summary>
        private static void Limit(float[] mix)
        {
            float peak = 0f;
            foreach (float sample in mix) peak = Mathf.Max(peak, Mathf.Abs(sample));
            if (peak <= 0.95f) return;
            float gain = 0.95f / peak;
            for (int i = 0; i < mix.Length; i++) mix[i] *= gain;
        }
    }
}
