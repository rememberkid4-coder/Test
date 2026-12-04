using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gape
{
    public enum S : byte
    {
        Click, Nope, Thud, Slap, Hide, Creak, Breath, ThumpGround, ThumpBark, Heart, Twig, Whisper, Wail, Hiss, Click2,
        Scream, Bite, Stab, ScreamAt, SlamAt, BiteAt, Chatter, Shriek, Grabbed, Slam, Death, KeyPress
    }

    /// Generates every sound at startup (3 random variants each) and plays them, 2D in your head or 3D in the forest.
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        readonly Dictionary<S, AudioClip[]> bank = new Dictionary<S, AudioClip[]>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource head;
        public AudioSource Wind, Sub, Whine, Chase;
        int rate;

        struct Recipe { public float Len; public bool Spatial; public Action<Synth> Make; }
        readonly Dictionary<S, Recipe> recipes = new Dictionary<S, Recipe>();

        void R(S s, float len, bool spatial, Action<Synth> make) => recipes[s] = new Recipe { Len = len, Spatial = spatial, Make = make };

        void Awake()
        {
            I = this;
            rate = AudioSettings.outputSampleRate > 0 ? Mathf.Min(AudioSettings.outputSampleRate, 48000) : 48000;
            Define();
            int seed = 7;
            foreach (var kv in recipes)
            {
                var v = new AudioClip[3];
                for (int i = 0; i < 3; i++) { var sy = new Synth(rate, kv.Value.Len, seed++); kv.Value.Make(sy); v[i] = sy.ToClip(kv.Key + "_" + i); }
                bank[kv.Key] = v;
            }
            head = gameObject.AddComponent<AudioSource>(); head.spatialBlend = 0; head.playOnAwake = false;
            for (int i = 0; i < 24; i++) pool.Add(MakeSource("sfx" + i));
            BuildBeds();
        }

        AudioSource MakeSource(string n)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 1; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 1.5f; a.maxDistance = 70f;
            a.dopplerLevel = 0; a.spread = 20;
            return a;
        }

        void Define()
        {
            R(S.Click, 0.12f, false, s => { s.Noise(Filt.Highpass, 3000, 0.7f, 0.35f, 0.015f); s.Noise(Filt.Bandpass, 1800, 4, 0.25f, 0.02f, 0.04f); });
            R(S.KeyPress, 0.1f, true, s => { s.Noise(Filt.Highpass, 2600, 0.7f, 0.4f, 0.02f); s.Tone(Wave.Square, 880, 860, 0.08f, 0.06f); });
            R(S.Nope, 0.2f, false, s => s.Tone(Wave.Square, 140, 120, 0.05f, 0.12f));
            R(S.Thud, 0.2f, false, s => s.Noise(Filt.Lowpass, 220, 0.7f, 0.5f, 0.12f));
            R(S.Slap, 0.1f, false, s => s.Noise(Filt.Bandpass, 900, 0.8f, 0.12f, 0.06f));
            R(S.Hide, 0.35f, true, s => { s.Noise(Filt.Bandpass, 900, 0.9f, 0.55f, 0.26f, 0, 180); s.Noise(Filt.Highpass, 2600, 0.8f, 0.3f, 0.04f); });
            R(S.Creak, 0.2f, true, s => { s.Noise(Filt.Highpass, 2300, 0.9f, 0.5f, 0.025f); s.Noise(Filt.Bandpass, 900, 4, 0.45f, 0.06f, 0.02f); s.Noise(Filt.Bandpass, 1500, 5, 0.3f, 0.04f, 0.09f); });
            R(S.Breath, 2.4f, true, s => { s.Noise(Filt.Lowpass, 420, 0.8f, 0.32f, 1.0f, 0, 150); s.Noise(Filt.Bandpass, 260, 2, 0.18f, 1.3f, 0.9f, 120); });
            R(S.ThumpGround, 0.25f, true, s => { s.Noise(Filt.Lowpass, 130, 0.8f, 0.55f, 0.16f, 0, 55); s.Noise(Filt.Bandpass, 700, 1.4f, 0.22f, 0.04f); });
            R(S.ThumpBark, 0.2f, true, s => { s.Noise(Filt.Lowpass, 260, 0.8f, 0.55f, 0.09f, 0, 120); s.Noise(Filt.Bandpass, 1500, 1.4f, 0.22f, 0.04f); });
            R(S.Heart, 0.5f, false, s => { s.Noise(Filt.Lowpass, 75, 0.9f, 0.55f, 0.13f); s.Tone(Wave.Sine, 58, 40, 0.22f, 0.14f); s.Noise(Filt.Lowpass, 62, 0.9f, 0.4f, 0.12f, 0.2f); });
            R(S.Twig, 0.6f, true, s => { s.Noise(Filt.Highpass, 2800, 0.8f, 0.7f, 0.02f); s.Noise(Filt.Bandpass, 1200, 6, 0.6f, 0.05f, 0.01f); s.Noise(Filt.Bandpass, 700, 3, 0.35f, 0.08f, 0.03f); if (s.Rnd < 0.5f) s.Noise(Filt.Bandpass, 1500, 6, 0.4f, 0.04f, 0.35f); });
            R(S.Whisper, 1.9f, true, s => { for (int i = 0; i < 7; i++) s.Noise(Filt.Bandpass, s.RR(1600, 3800), 5, s.RR(0.18f, 0.3f), s.RR(0.07f, 0.2f), i * 0.15f + s.RR(0, 0.06f)); s.Noise(Filt.Bandpass, 900, 1.5f, 0.12f, 1.1f, 0, 600); });
            R(S.Wail, 3f, true, s => { float f = s.RR(330, 460); s.Tone(Wave.Sine, f, f * 0.55f, 0.5f, 2.8f); s.Tone(Wave.Triangle, f * 1.5f, f * 0.8f, 0.25f, 2.4f); s.Noise(Filt.Bandpass, f * 3, 3, 0.25f, 2.2f, 0, f * 2); });
            R(S.Hiss, 0.6f, true, s => { s.Noise(Filt.Highpass, 3000, 0.7f, 0.9f, 0.5f, 0, 5000); s.Tone(Wave.Saw, 700, 2100, 0.25f, 0.45f); s.Noise(Filt.Bandpass, 600, 1, 0.6f, 0.3f, 0, 200); });
            R(S.Click2, 0.1f, true, s => { s.Noise(Filt.Highpass, 2600, 0.8f, 0.5f, 0.015f); s.Noise(Filt.Bandpass, 1900, 8, 0.4f, 0.03f, 0.02f); });
            R(S.Scream, 1f, false, s => { s.Tone(Wave.Saw, 380, 1900, 0.32f, 0.9f); s.Tone(Wave.Square, 190, 1250, 0.18f, 0.9f); s.Noise(Filt.Bandpass, 2400, 1.2f, 0.7f, 0.8f, 0, 1200); s.Noise(Filt.Lowpass, 150, 0.7f, 0.6f, 0.4f); });
            R(S.Bite, 0.5f, false, s => { s.Noise(Filt.Lowpass, 160, 0.8f, 0.9f, 0.18f); s.Noise(Filt.Bandpass, 2200, 3, 0.9f, 0.03f); s.Noise(Filt.Bandpass, 1400, 5, 0.8f, 0.04f, 0.02f); s.Noise(Filt.Bandpass, 3100, 6, 0.6f, 0.025f, 0.05f); s.Noise(Filt.Bandpass, 520, 1.3f, 0.7f, 0.35f, 0.04f, 180); s.Tone(Wave.Saw, 240, 90, 0.2f, 0.3f); });
            R(S.Stab, 1.3f, false, s => { s.Tone(Wave.Saw, 1320, 1180, 0.3f, 1.2f); s.Tone(Wave.Saw, 1397, 1250, 0.25f, 1.2f); s.Tone(Wave.Square, 1480, 1390, 0.12f, 1.0f); s.Noise(Filt.Highpass, 3500, 0.7f, 0.6f, 0.6f, 0, 6000); s.Noise(Filt.Lowpass, 90, 0.7f, 0.9f, 0.5f); });
            R(S.ScreamAt, 1f, true, s => { s.Tone(Wave.Saw, 380, 1900, 0.5f, 0.9f); s.Noise(Filt.Bandpass, 2400, 1.2f, 0.9f, 0.8f, 0, 1200); });
            R(S.SlamAt, 0.7f, true, s => { s.Noise(Filt.Lowpass, 110, 0.7f, 1.4f, 0.6f); s.Noise(Filt.Highpass, 2600, 0.7f, 0.7f, 0.04f); s.Noise(Filt.Bandpass, 600, 1.5f, 0.7f, 0.35f, 0.03f, 200); });
            R(S.BiteAt, 0.45f, true, s => { s.Noise(Filt.Lowpass, 160, 0.8f, 1.2f, 0.18f); s.Noise(Filt.Bandpass, 2200, 3, 1.0f, 0.03f); s.Noise(Filt.Bandpass, 520, 1.3f, 0.8f, 0.35f, 0.04f, 180); });
            R(S.Chatter, 0.3f, true, s => { for (int i = 0; i < 5; i++) s.Noise(Filt.Bandpass, s.RR(1800, 3300), 8, 0.22f, 0.03f, i * 0.045f); });
            R(S.Shriek, 1.4f, true, s => { s.Tone(Wave.Saw, 520, 1750, 0.24f, 1.3f); s.Tone(Wave.Square, 262, 880, 0.12f, 1.3f); s.Noise(Filt.Bandpass, 2600, 1.5f, 0.45f, 1.2f, 0, 900); });
            R(S.Grabbed, 0.7f, false, s => { s.Noise(Filt.Lowpass, 300, 0.7f, 0.7f, 0.25f); s.Tone(Wave.Saw, 180, 90, 0.2f, 0.6f); });
            R(S.Slam, 0.7f, false, s => { s.Noise(Filt.Lowpass, 110, 0.7f, 1.0f, 0.6f); s.Noise(Filt.Lowpass, 420, 0.8f, 0.7f, 0.25f); s.Noise(Filt.Highpass, 2600, 0.7f, 0.6f, 0.04f); s.Noise(Filt.Bandpass, 1500, 5, 0.7f, 0.05f, 0.01f); s.Noise(Filt.Bandpass, 600, 1.5f, 0.5f, 0.35f, 0.03f, 200); });
            R(S.Death, 4.2f, false, s => { s.Tone(Wave.Sine, 90, 32, 0.35f, 4); s.Noise(Filt.Lowpass, 200, 0.7f, 0.3f, 3, 0.2f, 60); });
        }

        void BuildBeds()
        {
            var rnd = new System.Random(99);
            // wind: brown-ish noise through a slowly gusting band-pass, 12 s loop
            double[] st = new double[4]; float br = 0;
            Wind = Bed("Wind", Synth.Loop("wind", rate, 12, i =>
            {
                br = br * 0.985f + (float)(rnd.NextDouble() * 2 - 1) * 0.12f;
                float t = (float)i / rate, f = 300 + 260 * (0.6f + 0.4f * Mathf.Sin(t * 0.52f) * Mathf.Sin(t * 0.21f + 1));
                return BandStep(br, f, 0.6f, st) * 2.2f;
            }));
            Sub = Bed("Sub", Synth.Loop("sub", rate, 4, i => { float t = (float)i / rate; return 0.5f * (Mathf.Sin(2 * Mathf.PI * 36 * t) + Mathf.Sin(2 * Mathf.PI * 38.5f * t)); }));
            Whine = Bed("Whine", Synth.Loop("whine", rate, 4, i => { float t = (float)i / rate; return 0.5f * (Mathf.Sin(2 * Mathf.PI * 1976 * t) + Mathf.Sin(2 * Mathf.PI * 2011 * t)); }));
            double[] cs = new double[4]; float[] fq = { 220, 233, 311, 329.5f };
            Chase = Bed("Chase", Synth.Loop("chase", rate, 4, i =>
            {
                float t = (float)i / rate, x = 0;
                foreach (var f in fq) { float ph = f * t; x += 2 * (ph - Mathf.Floor(ph)) - 1; }
                float trem = 0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * 7.5f * t);
                return BandStep(x * 0.25f, 900, 0.9f, cs) * trem * 1.6f;
            }));
        }

        float BandStep(float x, float f, float q, double[] z)
        {
            // state-variable band-pass, cheap enough to retune every sample
            double w = 2 * Math.Sin(Math.PI * Mathf.Min(f, rate * 0.2f) / rate);
            z[0] += w * z[1]; double hp = x - z[0] - z[1] / q; z[1] += w * hp;
            return (float)z[1];
        }

        AudioSource Bed(string n, AudioClip c)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.clip = c; a.loop = true; a.spatialBlend = 0; a.volume = 0; a.playOnAwake = false; a.Play();
            return a;
        }

        AudioClip Pick(S s) { var v = bank[s]; return v[UnityEngine.Random.Range(0, v.Length)]; }

        /// In your head (no position) or out in the world.
        public static void Play(S s, float vol = 1f) { if (I) I.head.PlayOneShot(I.Pick(s), Mathf.Clamp01(vol)); }

        public static void At(S s, Vector3 p, float vol = 1f)
        {
            if (!I || !U.Finite(p)) return;
            AudioSource best = null;
            foreach (var a in I.pool) if (!a.isPlaying) { best = a; break; }
            if (!best) best = I.pool[UnityEngine.Random.Range(0, I.pool.Count)];
            best.transform.position = p; best.clip = I.Pick(s); best.volume = Mathf.Clamp01(vol); best.pitch = UnityEngine.Random.Range(0.94f, 1.06f); best.Play();
        }
    }
}
