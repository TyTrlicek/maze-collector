using UnityEngine;

namespace MazeCollector
{
    /// <summary>
    /// Every sound in the game is synthesised here, so the project ships with no audio files and no licences to credit.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;

        // C major pentatonic, so every pickup chime lands on a pleasant, ascending note.
        static readonly int[] PentatonicSemitones = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21 };

        public static float Frequency(int semitonesFromA3) => 220f * Mathf.Pow(2f, semitonesFromA3 / 12f);

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Bell(float freq, float t, float decay)
        {
            float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t / 0.004f);
            float s = Mathf.Sin(2f * Mathf.PI * freq * t)
                      + 0.40f * Mathf.Sin(2f * Mathf.PI * freq * 2.01f * t) * Mathf.Exp(-t * 2f)
                      + 0.16f * Mathf.Sin(2f * Mathf.PI * freq * 3.99f * t) * Mathf.Exp(-t * 4f);
            return s * env;
        }

        /// <summary>The nth pickup chime, climbing the pentatonic scale.</summary>
        public static AudioClip Pickup(int index)
        {
            int step = PentatonicSemitones[Mathf.Clamp(index, 0, PentatonicSemitones.Length - 1)];
            float freq = Frequency(step + 12);
            int n = (int)(Rate * 1.6f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                data[i] = Bell(freq, t, 2.6f) * 0.34f + Bell(freq * 1.5f, t, 3.6f) * 0.08f;
            }
            return Make("Pickup" + index, data);
        }

        /// <summary>A soft rising shimmer when the exit opens.</summary>
        public static AudioClip GateOpen()
        {
            int n = (int)(Rate * 2.2f);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / 2.2f;
                float freq = Mathf.Lerp(220f, 880f, u * u);
                phase += 2f * Mathf.PI * freq / Rate;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u)) * Mathf.Exp(-u * 0.6f);
                data[i] = (Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 2f) * 0.18f) * env * 0.35f;
            }
            return Make("GateOpen", data);
        }

        /// <summary>A gentle major arpeggio that rings out on victory.</summary>
        public static AudioClip Win()
        {
            int[] notes = { 0, 4, 7, 12, 16, 19, 24 };
            float length = 5.5f;
            int n = (int)(Rate * length);
            var data = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                float freq = Frequency(notes[k] + 12);
                int start = (int)(Rate * k * 0.16f);
                for (int i = start; i < n; i++)
                {
                    float t = (float)(i - start) / Rate;
                    if (t > 4f) break;
                    data[i] += Bell(freq, t, 1.1f) * 0.2f;
                }
            }
            return Make("Win", data);
        }

        /// <summary>A muted footstep: a short low thump plus a breath of filtered noise.</summary>
        public static AudioClip Footstep(int variant)
        {
            int n = (int)(Rate * 0.18f);
            var data = new float[n];
            var rng = new System.Random(1000 + variant);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.12f;
                float thump = Mathf.Sin(2f * Mathf.PI * (70f + variant * 6f) * t) * Mathf.Exp(-t * 38f);
                data[i] = (thump * 0.55f + lp * 0.45f * Mathf.Exp(-t * 32f)) * 0.55f;
            }
            return Make("Step" + variant, data);
        }

        /// <summary>A one-second "lub-dub" loop. Played faster and louder as the enemy closes in.</summary>
        public static AudioClip Heartbeat()
        {
            int n = Rate;
            var data = new float[n];
            void Thump(float start, float amp)
            {
                int s0 = (int)(start * Rate);
                for (int i = s0; i < n; i++)
                {
                    float t = (float)(i - s0) / Rate;
                    if (t > 0.22f) break;
                    float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 20f);
                    data[i] += (Mathf.Sin(2f * Mathf.PI * 58f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 92f * t)) * env * amp;
                }
            }
            Thump(0.0f, 0.9f);
            Thump(0.27f, 0.6f);
            return Make("Heartbeat", data);
        }

        /// <summary>A low, dissonant hit when the enemy catches you.</summary>
        public static AudioClip Caught()
        {
            int n = (int)(Rate * 1.3f);
            var data = new float[n];
            var rng = new System.Random(77);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.06f;
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 3.2f);
                float tone = Mathf.Sin(2f * Mathf.PI * 55f * t) + Mathf.Sin(2f * Mathf.PI * 58.3f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 82f * t);
                data[i] = (tone * 0.32f + lp * 0.5f * Mathf.Exp(-t * 9f)) * env;
            }
            return Make("Caught", data);
        }

        /// <summary>A bright rising sweep with a bell on top: the shield snapping on.</summary>
        public static AudioClip ShieldOn()
        {
            int n = (int)(Rate * 0.9f);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / 0.9f;
                float freq = Mathf.Lerp(420f, 1500f, 1f - (1f - u) * (1f - u));
                phase += 2f * Mathf.PI * freq / Rate;
                float env = Mathf.Min(1f, t / 0.01f) * Mathf.Exp(-t * 3.2f);
                data[i] = (Mathf.Sin(phase) * 0.5f + Mathf.Sin(phase * 2f) * 0.18f) * env * 0.38f
                          + Bell(1760f, t, 4f) * 0.12f;
            }
            return Make("ShieldOn", data);
        }

        /// <summary>A softer falling tone: the shield fading.</summary>
        public static AudioClip ShieldOff()
        {
            int n = (int)(Rate * 0.7f);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / 0.7f;
                float freq = Mathf.Lerp(1100f, 260f, u);
                phase += 2f * Mathf.PI * freq / Rate;
                float env = Mathf.Min(1f, t / 0.01f) * Mathf.Exp(-t * 5f);
                data[i] = Mathf.Sin(phase) * env * 0.28f;
            }
            return Make("ShieldOff", data);
        }

        /// <summary>Two quick bells: the shield is ready again.</summary>
        public static AudioClip ShieldReady()
        {
            int n = (int)(Rate * 0.9f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float t2 = t - 0.12f;
                data[i] = Bell(988f, t, 5f) * 0.22f + (t2 > 0f ? Bell(1319f, t2, 4.5f) * 0.22f : 0f);
            }
            return Make("ShieldReady", data);
        }

        /// <summary>A short, quiet blip for menu hover and press.</summary>
        public static AudioClip Tick()
        {
            int n = (int)(Rate * 0.12f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                data[i] = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 45f) * 0.18f;
            }
            return Make("Tick", data);
        }

        /// <summary>A soft low knock for the locked exit.</summary>
        public static AudioClip Locked()
        {
            int n = (int)(Rate * 0.5f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                data[i] = (Mathf.Sin(2f * Mathf.PI * 110f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 165f * t)) * Mathf.Exp(-t * 7f) * 0.22f;
            }
            return Make("Locked", data);
        }

        /// <summary>
        /// A slowly breathing pad that loops with no seam. Each partial is snapped to a whole number of cycles
        /// over the loop length, so the last sample flows straight into the first.
        /// </summary>
        public static AudioClip AmbientPad()
        {
            const float length = 32f;
            int n = (int)(Rate * length);
            var data = new float[n];

            float Snap(float f) => Mathf.Round(f * length) / length;
            float[] freqs = { Snap(Frequency(-24)), Snap(Frequency(-17)), Snap(Frequency(-12)), Snap(Frequency(-5)), Snap(Frequency(2)) };
            float[] amps = { 0.34f, 0.2f, 0.22f, 0.12f, 0.06f };
            float[] lfoRates = { 1f / 32f, 3f / 32f, 2f / 32f, 5f / 32f, 4f / 32f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float lfo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * lfoRates[k] * t + k);
                    s += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * amps[k] * lfo;
                    s += Mathf.Sin(2f * Mathf.PI * Snap(freqs[k] * 1.003f) * t) * amps[k] * 0.4f * lfo;
                }
                data[i] = s * 0.35f;
            }
            return Make("AmbientPad", data);
        }
    }
}
