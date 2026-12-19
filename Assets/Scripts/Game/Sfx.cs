// SPDX-License-Identifier: AGPL-3.0-only
// Selbst erzeugte Geräusche (keine Tondateien): Hüpfer, Kampfgeräusche, Zauber, Fanfare und Monster-Gebrabbel.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MonsterChess
{
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        const int Rate = 44100;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioClip[] syllables;
        public bool Enabled = true;
        public float Volume = 0.8f;
        System.Random rnd = new System.Random(7);

        void Awake()
        {
            I = this;
            for (int i = 0; i < 20; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                pool.Add(s);
            }
            Build();
        }

        float Noise() => (float)(rnd.NextDouble() * 2 - 1);

        delegate float Gen(float t, float dur);

        AudioClip Make(string name, float dur, Gen g)
        {
            int n = Mathf.CeilToInt(dur * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float fade = Mathf.Clamp01((dur - t) / 0.02f) * Mathf.Clamp01(t / 0.004f);
                data[i] = Mathf.Clamp(g(t, dur), -1f, 1f) * fade;
            }
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(data, 0);
            clips[name] = c;
            return c;
        }

        static float Sweep(float t, float f0, float f1, float dur, ref float phase)
        {
            float f = Mathf.Lerp(f0, f1, t / dur);
            phase += 2 * Mathf.PI * f / Rate;
            return Mathf.Sin(phase);
        }

        void Build()
        {
            float ph = 0;
            Make("hop", 0.11f, (t, d) => Sweep(t, 320, 760, d, ref ph) * (1 - t / d) * 0.5f);
            ph = 0;
            Make("boing", 0.28f, (t, d) =>
            {
                float f = Mathf.Lerp(520, 200, t / d) * (1 + 0.08f * Mathf.Sin(t * 70));
                ph += 2 * Mathf.PI * f / Rate;
                return Mathf.Sin(ph) * Mathf.Exp(-t * 9) * 0.55f;
            });
            float lp = 0;
            Make("step", 0.07f, (t, d) => { lp += (Noise() - lp) * 0.15f; return lp * Mathf.Exp(-t * 60) * 1.6f; });
            lp = 0;
            Make("thud", 0.22f, (t, d) =>
            {
                lp += (Noise() - lp) * 0.08f;
                return (Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(110, 45, t / d) * t) * 0.8f + lp * 1.5f) * Mathf.Exp(-t * 16);
            });
            lp = 0; float bp = 0;
            Make("whoosh", 0.38f, (t, d) =>
            {
                float k = Mathf.Lerp(0.02f, 0.35f, Mathf.Sin(Mathf.PI * t / d));
                lp += (Noise() - lp) * k; bp += (lp - bp) * 0.1f;
                return (lp - bp) * Mathf.Sin(Mathf.PI * t / d) * 1.4f;
            });
            lp = 0; ph = 0;
            Make("bam", 0.42f, (t, d) =>
            {
                lp += (Noise() - lp) * 0.3f;
                ph += 2 * Mathf.PI * Mathf.Lerp(150, 38, Mathf.Sqrt(t / d)) / Rate;
                return Mathf.Sin(ph) * Mathf.Exp(-t * 7) * 0.95f + lp * Mathf.Exp(-t * 18) * 0.9f;
            });
            lp = 0; ph = 0;
            Make("pow", 0.3f, (t, d) =>
            {
                lp += (Noise() - lp) * 0.5f;
                ph += 2 * Mathf.PI * Mathf.Lerp(330, 90, t / d) / Rate;
                float sq = Mathf.Sign(Mathf.Sin(ph)) * 0.35f;
                return sq * Mathf.Exp(-t * 10) + lp * Mathf.Exp(-t * 25) * 0.8f;
            });
            lp = 0;
            Make("poof", 0.5f, (t, d) => { lp += (Noise() - lp) * 0.06f; return lp * 2.2f * Mathf.Sin(Mathf.PI * Mathf.Pow(t / d, 0.4f)); });
            Make("sparkle", 0.6f, (t, d) =>
            {
                float[] fs = { 1320, 1760, 2093, 2637, 3136 };
                int k = Mathf.Min(fs.Length - 1, (int)(t / 0.09f));
                float lt = t - k * 0.09f;
                return Mathf.Sin(2 * Mathf.PI * fs[k] * t) * Mathf.Exp(-lt * 18) * 0.35f;
            });
            Make("magic", 0.8f, (t, d) =>
            {
                float f = 440 * Mathf.Pow(2, Mathf.Floor(t / 0.08f) % 8 / 12f * 4);
                return Mathf.Sin(2 * Mathf.PI * f * t) * (0.5f + 0.5f * Mathf.Sin(t * 60)) * (1 - t / d) * 0.35f;
            });
            ph = 0;
            Make("zap", 0.3f, (t, d) =>
            {
                float f = Mathf.Lerp(1600, 180, t / d);
                ph += f / Rate;
                return ((ph % 1f) * 2 - 1) * (1 - t / d) * 0.35f;
            });
            ph = 0;
            Make("squeak", 0.14f, (t, d) => Sweep(t, 900, 1700, d, ref ph) * 0.4f * Mathf.Sin(Mathf.PI * t / d));
            ph = 0;
            Make("select", 0.08f, (t, d) => Sweep(t, 700, 1050, d, ref ph) * 0.35f * (1 - t / d));
            Make("illegal", 0.25f, (t, d) => (Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 110 * t)) * 0.2f) * (1 - t / d));
            Make("check", 0.6f, (t, d) => Mathf.Sin(2 * Mathf.PI * (((int)(t / 0.15f)) % 2 == 0 ? 880 : 660) * t) * 0.3f);
            Make("fanfare", 1.5f, (t, d) =>
            {
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                float s = 0;
                if (t < 0.6f)
                {
                    int k = (int)(t / 0.15f);
                    float lt = t - k * 0.15f;
                    float f = notes[Mathf.Min(k, 3)];
                    s = (Mathf.Sin(2 * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4 * Mathf.PI * f * t)) * Mathf.Exp(-lt * 4) * 0.35f;
                }
                else
                {
                    foreach (var f in notes) s += Mathf.Sin(2 * Mathf.PI * f * t) * 0.12f;
                    s *= Mathf.Exp(-(t - 0.6f) * 2.2f) * (1 + 0.1f * Mathf.Sin(t * 35));
                }
                return s;
            });
            ph = 0;
            Make("sad", 1.8f, (t, d) =>
            {
                float[] notes = { 392f, 369.99f, 349.23f, 329.63f };
                int k = Mathf.Min(3, (int)(t / 0.38f));
                float lt = t - k * 0.38f;
                float f = notes[k] * (k == 3 ? (1 + 0.03f * Mathf.Sin(lt * 30)) : 1);
                ph += 2 * Mathf.PI * f / Rate;
                float env = k == 3 ? Mathf.Exp(-lt * 1.2f) : Mathf.Sin(Mathf.PI * Mathf.Clamp01(lt / 0.36f));
                float saw = 0;
                for (int h = 1; h < 6; h++) saw += Mathf.Sin(ph * h) / h;
                return saw * env * 0.25f;
            });
            Make("tweet", 0.5f, (t, d) =>
            {
                float f = 2200 + 500 * Mathf.Sin(t * 50);
                return Mathf.Sin(2 * Mathf.PI * f * t) * 0.15f * (Mathf.Sin(t * 25) > 0 ? 1 : 0.2f) * (1 - t / d);
            });
            lp = 0;
            Make("snore", 1.2f, (t, d) => { lp += (Noise() - lp) * 0.03f; return lp * 2.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * t / d), 2) * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 30 * t)); });
            lp = 0;
            Make("sneeze", 0.6f, (t, d) =>
            {
                if (t < 0.35f) { float f = Mathf.Lerp(300, 700, t / 0.35f); return Mathf.Sin(2 * Mathf.PI * f * t) * 0.15f * (t / 0.35f); }
                lp += (Noise() - lp) * 0.6f;
                return lp * Mathf.Exp(-(t - 0.35f) * 12) * 0.9f;
            });
            Make("pop", 0.08f, (t, d) => Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(900, 300, t / d) * t) * (1 - t / d) * 0.5f);

            // Silben für das Gebrabbel: unterschiedliche "Vokale" über Obertöne
            float[][] vowels =
            {
                new[] { 1f, 0.8f, 0.5f, 0.2f, 0.1f },
                new[] { 1f, 0.3f, 0.1f, 0.4f, 0.3f },
                new[] { 1f, 0.9f, 0.2f, 0.05f, 0.02f },
                new[] { 1f, 0.2f, 0.6f, 0.1f, 0.2f },
            };
            syllables = new AudioClip[vowels.Length];
            for (int v = 0; v < vowels.Length; v++)
            {
                var amps = vowels[v];
                syllables[v] = Make("syl" + v, 0.12f, (t, d) =>
                {
                    float f = 300 * (1 + 0.15f * (t / d));
                    float s = 0;
                    for (int h = 0; h < amps.Length; h++) s += Mathf.Sin(2 * Mathf.PI * f * (h + 1) * t) * amps[h];
                    return s * 0.22f * Mathf.Sin(Mathf.PI * t / d);
                });
            }
        }

        AudioSource FreeSource()
        {
            foreach (var s in pool) if (!s.isPlaying) return s;
            return pool[0];
        }

        public void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (!Enabled || !clips.TryGetValue(name, out var c)) return;
            var s = FreeSource();
            s.clip = c;
            s.volume = vol * Volume;
            s.pitch = pitch * Random.Range(0.96f, 1.04f);
            s.Play();
        }

        /// Monster-Stimme: kurzes Gebrabbel in der Tonhöhe der Figur.
        public void Babble(float pitch, int syllableCount = 3, float vol = 0.8f)
        {
            if (!Enabled) return;
            StartCoroutine(BabbleRoutine(pitch, syllableCount, vol));
        }

        IEnumerator BabbleRoutine(float pitch, int count, float vol)
        {
            for (int i = 0; i < count; i++)
            {
                var s = FreeSource();
                s.clip = syllables[Random.Range(0, syllables.Length)];
                s.pitch = pitch * Random.Range(0.85f, 1.2f);
                s.volume = vol * Volume;
                s.Play();
                yield return new WaitForSeconds(Random.Range(0.07f, 0.12f));
            }
        }
    }
}
