using UnityEngine;

namespace Grimgrave.Audio
{
    /// <summary>
    /// Tiny offline synthesiser: oscillators, noise, filters, envelopes and a simple reverb, all writing into
    /// float sample buffers that become AudioClips.
    /// </summary>
    public sealed class Synth
    {
        public const int SampleRate = 22050;

        private readonly System.Random random;

        public Synth(int seed)
        {
            random = new System.Random(seed);
        }

        public float[] Buffer(float seconds) => new float[Mathf.Max(1, Mathf.CeilToInt(seconds * SampleRate))];

        public float Noise() => (float)(random.NextDouble() * 2.0 - 1.0);
        public float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        public static float Time(int index) => index / (float)SampleRate;

        // ---- Generators (mix into the buffer) ---------------------------------------------------

        /// <summary>Adds a sine whose frequency glides from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public void Sine(float[] buffer, float from, float to, float amplitude, float decay, float start = 0f,
            float duration = -1f, float vibratoRate = 0f, float vibratoDepth = 0f)
        {
            Oscillate(buffer, from, to, amplitude, decay, start, duration, vibratoRate, vibratoDepth, Waveform.Sine);
        }

        public void Saw(float[] buffer, float from, float to, float amplitude, float decay, float start = 0f,
            float duration = -1f, float vibratoRate = 0f, float vibratoDepth = 0f)
        {
            Oscillate(buffer, from, to, amplitude, decay, start, duration, vibratoRate, vibratoDepth, Waveform.Saw);
        }

        private enum Waveform
        {
            Sine,
            Saw
        }

        private static void Oscillate(float[] buffer, float from, float to, float amplitude, float decay, float start,
            float duration, float vibratoRate, float vibratoDepth, Waveform waveform)
        {
            int first = Mathf.Clamp(Mathf.RoundToInt(start * SampleRate), 0, buffer.Length);
            int length = duration > 0f ? Mathf.RoundToInt(duration * SampleRate) : buffer.Length - first;
            int last = Mathf.Min(buffer.Length, first + length);
            double phase = 0;
            for (int i = first; i < last; i++)
            {
                float t = (i - first) / (float)SampleRate;
                float progress = (i - first) / (float)Mathf.Max(1, last - first);
                float frequency = Mathf.Lerp(from, to, progress) * (1f + Mathf.Sin(t * vibratoRate * Mathf.PI * 2f) * vibratoDepth);
                phase += frequency / SampleRate;
                float p = (float)(phase - System.Math.Floor(phase));
                float sample = waveform == Waveform.Sine ? Mathf.Sin(p * Mathf.PI * 2f) : p * 2f - 1f;
                float envelope = Mathf.Exp(-t * decay) * Mathf.Min(1f, t * 400f) * Mathf.Min(1f, (last - i) / 200f);
                buffer[i] += sample * amplitude * envelope;
            }
        }

        /// <summary>Adds white noise with an exponential decay.</summary>
        public void NoiseBurst(float[] buffer, float amplitude, float decay, float start = 0f, float duration = -1f,
            float attack = 0.002f)
        {
            int first = Mathf.Clamp(Mathf.RoundToInt(start * SampleRate), 0, buffer.Length);
            int length = duration > 0f ? Mathf.RoundToInt(duration * SampleRate) : buffer.Length - first;
            int last = Mathf.Min(buffer.Length, first + length);
            for (int i = first; i < last; i++)
            {
                float t = (i - first) / (float)SampleRate;
                float envelope = Mathf.Exp(-t * decay) * Mathf.Min(1f, t / Mathf.Max(0.0001f, attack)) * Mathf.Min(1f, (last - i) / 200f);
                buffer[i] += Noise() * amplitude * envelope;
            }
        }

        /// <summary>A church-bell strike: inharmonic partials with long, staggered decays.</summary>
        public void Bell(float[] buffer, float fundamental, float amplitude, float start = 0f, float length = 1f)
        {
            float[] ratios = { 0.5f, 1f, 1.19f, 1.56f, 2f, 2.51f, 2.66f, 3.01f, 4.1f };
            float[] gains = { 0.6f, 1f, 0.55f, 0.45f, 0.5f, 0.3f, 0.2f, 0.22f, 0.12f };
            for (int i = 0; i < ratios.Length; i++)
                Sine(buffer, fundamental * ratios[i], fundamental * ratios[i] * 0.999f, amplitude * gains[i] * 0.3f,
                    (0.8f + i * 0.9f) / length, start);
        }

        /// <summary>A plucked string (Karplus–Strong).</summary>
        public void Pluck(float[] buffer, float frequency, float amplitude, float damping = 0.996f, float start = 0f)
        {
            int period = Mathf.Max(2, Mathf.RoundToInt(SampleRate / frequency));
            var line = new float[period];
            for (int i = 0; i < period; i++) line[i] = Noise();
            int first = Mathf.Clamp(Mathf.RoundToInt(start * SampleRate), 0, buffer.Length);
            int index = 0;
            for (int i = first; i < buffer.Length; i++)
            {
                int next = (index + 1) % period;
                float sample = line[index];
                line[index] = (line[index] + line[next]) * 0.5f * damping;
                index = next;
                buffer[i] += sample * amplitude;
            }
        }

        /// <summary>Short random metallic pings, as from coins or shattering glass.</summary>
        public void Glints(float[] buffer, int count, float minFrequency, float maxFrequency, float spread, float amplitude, float start = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                float time = start + Range(0f, spread);
                float frequency = Range(minFrequency, maxFrequency);
                Sine(buffer, frequency, frequency, amplitude, Range(18f, 35f), time, 0.4f);
                Sine(buffer, frequency * 2.76f, frequency * 2.76f, amplitude * 0.35f, 45f, time, 0.2f);
            }
        }

        // ---- Processors -------------------------------------------------------------------------

        /// <summary>State-variable filter. Mode 0 = low-pass, 1 = band-pass, 2 = high-pass. Cutoff may sweep.</summary>
        public static void Filter(float[] buffer, float cutoffStart, float cutoffEnd, int mode, float resonance = 0.6f)
        {
            float low = 0f, band = 0f;
            float damping = Mathf.Clamp(2f - 2f * resonance, 0.1f, 2f);
            for (int i = 0; i < buffer.Length; i++)
            {
                float cutoff = Mathf.Lerp(cutoffStart, cutoffEnd, i / (float)buffer.Length);
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(cutoff, SampleRate * 0.24f) / SampleRate);
                low += f * band;
                float high = buffer[i] - low - damping * band;
                band += f * high;
                buffer[i] = mode == 0 ? low : mode == 1 ? band : high;
            }
        }

        /// <summary>Multiplies by a slow sine, for tremolo and wobble.</summary>
        public static void Tremolo(float[] buffer, float rate, float depth)
        {
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] *= 1f - depth * 0.5f * (1f + Mathf.Sin(Time(i) * rate * Mathf.PI * 2f));
        }

        /// <summary>Fades the start and end in and out.</summary>
        public static void Fade(float[] buffer, float fadeIn, float fadeOut)
        {
            int inSamples = Mathf.RoundToInt(fadeIn * SampleRate), outSamples = Mathf.RoundToInt(fadeOut * SampleRate);
            for (int i = 0; i < buffer.Length; i++)
            {
                float gain = 1f;
                if (inSamples > 0 && i < inSamples) gain *= i / (float)inSamples;
                if (outSamples > 0 && i > buffer.Length - outSamples) gain *= (buffer.Length - i) / (float)outSamples;
                buffer[i] *= gain;
            }
        }

        /// <summary>A small Schroeder reverb: parallel combs into an all-pass, mixed with the dry signal.</summary>
        public static void Reverb(float[] buffer, float mix, float size = 1f)
        {
            int[] combDelays = { 1116, 1188, 1277, 1356 };
            var wet = new float[buffer.Length];
            foreach (int baseDelay in combDelays)
            {
                int delay = Mathf.RoundToInt(baseDelay * 0.5f * size);
                var line = new float[delay];
                int index = 0;
                for (int i = 0; i < buffer.Length; i++)
                {
                    float output = line[index];
                    line[index] = buffer[i] + output * 0.78f;
                    index = (index + 1) % delay;
                    wet[i] += output * 0.25f;
                }
            }
            int allpassDelay = Mathf.RoundToInt(278 * size);
            var allpass = new float[allpassDelay];
            int a = 0;
            for (int i = 0; i < buffer.Length; i++)
            {
                float delayed = allpass[a];
                float input = wet[i];
                allpass[a] = input + delayed * 0.5f;
                a = (a + 1) % allpassDelay;
                buffer[i] = buffer[i] * (1f - mix) + (delayed - input * 0.5f) * mix;
            }
        }

        public static void Normalize(float[] buffer, float peak = 0.9f)
        {
            float max = 0.0001f;
            foreach (float sample in buffer) max = Mathf.Max(max, Mathf.Abs(sample));
            float gain = peak / max;
            for (int i = 0; i < buffer.Length; i++) buffer[i] *= gain;
        }

        /// <summary>Crossfades the tail into the head so the clip loops without a click.</summary>
        public static float[] MakeLoop(float[] buffer, float crossfade)
        {
            int fade = Mathf.Min(buffer.Length / 2, Mathf.RoundToInt(crossfade * SampleRate));
            var looped = new float[buffer.Length - fade];
            for (int i = 0; i < looped.Length; i++)
            {
                looped[i] = buffer[i];
                if (i < fade)
                {
                    float t = i / (float)fade;
                    looped[i] = buffer[i] * t + buffer[looped.Length + i] * (1f - t);
                }
            }
            return looped;
        }

        public static AudioClip ToClip(string name, float[] buffer)
        {
            var clip = AudioClip.Create(name, buffer.Length, 1, SampleRate, false);
            clip.SetData(buffer, 0);
            return clip;
        }
    }
}
