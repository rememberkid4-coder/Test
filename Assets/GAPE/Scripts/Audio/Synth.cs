using System;
using UnityEngine;

namespace Gape
{
    public enum Wave { Sine, Square, Saw, Triangle }
    public enum Filt { Lowpass, Highpass, Bandpass }

    /// Offline synthesiser: every sound in the game is generated at startup from filtered noise and swept tones
    /// (same recipes as the WebXR build's Web Audio graph), so the project ships no audio files.
    public sealed class Synth
    {
        public readonly int Rate;
        public float[] Buf;
        readonly System.Random rng;
        public Synth(int rate, float seconds, int seed) { Rate = rate; Buf = new float[Mathf.CeilToInt(seconds * rate)]; rng = new System.Random(seed); }

        public float RR(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        public float Rnd => (float)rng.NextDouble();

        struct Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            public void Set(Filt t, float f, float q, int rate)
            {
                f = Mathf.Clamp(f, 10f, rate * 0.45f); q = Mathf.Max(0.05f, q);
                double w = 2 * Math.PI * f / rate, cs = Math.Cos(w), sn = Math.Sin(w), al = sn / (2 * q), a0 = 1 + al;
                double B0, B1, B2;
                switch (t)
                {
                    case Filt.Lowpass: B0 = (1 - cs) / 2; B1 = 1 - cs; B2 = (1 - cs) / 2; break;
                    case Filt.Highpass: B0 = (1 + cs) / 2; B1 = -(1 + cs); B2 = (1 + cs) / 2; break;
                    default: B0 = al; B1 = 0; B2 = -al; break;   // band-pass, 0 dB peak (Web Audio's bandpass)
                }
                b0 = (float)(B0 / a0); b1 = (float)(B1 / a0); b2 = (float)(B2 / a0); a1 = (float)(-2 * cs / a0); a2 = (float)((1 - al) / a0);
            }
            public float Run(float x) { float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; }
        }

        /// Filtered white noise, exponential decay from gain to silence over dur, optional exponential filter sweep.
        public void Noise(Filt type, float freq, float q, float gain, float dur, float delay = 0, float freqEnd = 0, float pan = 0)
        {
            int s0 = (int)(delay * Rate), n = (int)(dur * Rate);
            var bq = new Biquad(); bq.Set(type, freq, q, Rate);
            float rate = RR(0.85f, 1.15f);
            for (int i = 0; i < n; i++)
            {
                int k = s0 + i; if (k >= Buf.Length) break;
                float t = (float)i / n;
                if (freqEnd > 0 && (i & 31) == 0) bq.Set(type, freq * Mathf.Pow(freqEnd / freq, t), q, Rate);
                float env = gain * Mathf.Pow(0.0001f / Mathf.Max(gain, 1e-4f), t);
                float x = (float)(rng.NextDouble() * 2 - 1) * rate;
                Buf[k] += bq.Run(x) * env;
            }
        }

        /// Oscillator swept exponentially f0 -> f1; 20 ms attack then exponential decay.
        public void Tone(Wave w, float f0, float f1, float gain, float dur, float delay = 0)
        {
            int s0 = (int)(delay * Rate), n = (int)(dur * Rate); double ph = 0;
            for (int i = 0; i < n; i++)
            {
                int k = s0 + i; if (k >= Buf.Length) break;
                float t = (float)i / n, sec = (float)i / Rate;
                float f = f0 * Mathf.Pow(f1 / f0, t); ph += f / Rate; ph -= Math.Floor(ph);
                float env = sec < 0.02f ? gain * Mathf.Pow(gain / 0.0001f, sec / 0.02f - 1) : gain * Mathf.Pow(0.0001f / gain, (sec - 0.02f) / Mathf.Max(1e-3f, dur - 0.02f));
                Buf[k] += Osc(w, (float)ph) * env;
            }
        }

        public static float Osc(Wave w, float ph)
        {
            switch (w)
            {
                case Wave.Square: return ph < 0.5f ? 1 : -1;
                case Wave.Saw: return 2 * ph - 1;
                case Wave.Triangle: return 1 - 4 * Mathf.Abs(ph - 0.5f);
                default: return Mathf.Sin(ph * Mathf.PI * 2);
            }
        }

        public AudioClip ToClip(string name, bool soft = true)
        {
            int last = Buf.Length - 1; while (last > 0 && Mathf.Abs(Buf[last]) < 1e-5f) last--;
            var data = new float[Mathf.Max(64, last + 1)];
            for (int i = 0; i < data.Length; i++) data[i] = soft ? (float)Math.Tanh(Buf[i]) : Mathf.Clamp(Buf[i], -1, 1);
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// A seamless loop: rendered twice as long and the second half kept (filters settled); its last 50 ms are
        /// crossfaded into the samples that led up to its first one, so the end flows straight into the start.
        public static AudioClip Loop(string name, int rate, float seconds, Func<int, float> sample)
        {
            int n = (int)(seconds * rate), fade = rate / 20;
            var two = new float[n * 2];
            for (int i = 0; i < two.Length; i++) two[i] = sample(i);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = two[n + i];
            for (int i = 0; i < fade; i++) { float k = (float)(i + 1) / fade; int j = n - fade + i; d[j] = d[j] * (1 - k) + two[n - fade + i] * k; }
            var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
        }
    }
}
