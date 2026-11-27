using System;
using System.Collections.Generic;
using UnityEngine;

namespace CryptoHeist
{
    /// <summary>All sound effects are synthesised at startup - no audio files needed.</summary>
    public static class Sfx
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static AudioSource source2D;
        static System.Random rng = new System.Random(3);

        static float Noise() { return (float)(rng.NextDouble() * 2 - 1); }
        static float Sin(float hz, float t) { return Mathf.Sin(2 * Mathf.PI * hz * t); }
        static float Sq(float hz, float t) { return Sin(hz, t) > 0 ? 1f : -1f; }

        static AudioClip Make(string name, float dur, Func<float, float> f)
        {
            int n = Mathf.CeilToInt(dur * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float fadeOut = Mathf.Clamp01((dur - t) * 200f);
                data[i] = Mathf.Clamp(f(t), -1f, 1f) * fadeOut;
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            clips[name] = clip;
            return clip;
        }

        static void Build()
        {
            if (clips.Count > 0) return;
            Make("pistol", 0.25f, t => Noise() * Mathf.Exp(-t * 28) * 0.8f + Sin(160, t) * Mathf.Exp(-t * 18) * 0.6f);
            Make("smg", 0.14f, t => Noise() * Mathf.Exp(-t * 45) * 0.7f + Sin(220, t) * Mathf.Exp(-t * 30) * 0.4f);
            Make("shotgun", 0.45f, t => Noise() * Mathf.Exp(-t * 11) * 0.9f + Sin(90, t) * Mathf.Exp(-t * 9) * 0.7f);
            Make("rifle", 0.22f, t => Noise() * Mathf.Exp(-t * 26) * 0.8f + Sin(120, t) * Mathf.Exp(-t * 20) * 0.6f);
            Make("sniper", 0.7f, t => Noise() * Mathf.Exp(-t * 7) * 0.9f + Sin(70, t) * Mathf.Exp(-t * 5) * 0.8f);
            Make("taser", 0.35f, t => Sq(95, t) * (0.4f + 0.3f * Noise()) * Mathf.Exp(-t * 3));
            Make("hit", 0.05f, t => Sin(1400, t) * Mathf.Exp(-t * 60) * 0.6f);
            Make("beep", 0.08f, t => Sin(880, t) * 0.4f);
            Make("key", 0.05f, t => Sin(1250, t) * 0.35f);
            Make("error", 0.22f, t => Sq(170, t) * 0.3f);
            Make("hack", 0.42f, t => Sin(t < 0.14f ? 660 : (t < 0.28f ? 990 : 1320), t) * 0.4f);
            Make("coin", 0.22f, t => Sin(t < 0.08f ? 1568 : 2093, t) * Mathf.Exp(-t * 8) * 0.45f);
            Make("alarm", 1.0f, t => Sin(t < 0.5f ? 720 : 960, t) * 0.5f);
            Make("explode", 0.9f, t => (Noise() * 0.7f + Sin(55, t)) * Mathf.Exp(-t * 5));
            Make("build", 0.12f, t => (Sin(110, t) + Noise() * 0.3f) * Mathf.Exp(-t * 30) * 0.7f);
            Make("reload", 0.3f, t => ((t < 0.04f) || (t > 0.2f && t < 0.24f)) ? Noise() * 0.5f : 0f);
            Make("drop", 0.6f, t => Sin(300 + 500 * t, t) * 0.3f * Mathf.Exp(-t * 3));
        }

        public static AudioClip Clip(string name)
        {
            Build();
            AudioClip c;
            clips.TryGetValue(name, out c);
            return c;
        }

        /// <summary>Positional one-shot, heard by every connected player.</summary>
        public static void Play(string name, Vector3 pos, float volume = 1f)
        {
            PlayLocal(name, pos, volume);
            Net.FxSound(name, pos, volume);
        }

        /// <summary>Positional one-shot on this machine only.</summary>
        public static void PlayLocal(string name, Vector3 pos, float volume)
        {
            var c = Clip(name);
            if (c != null) AudioSource.PlayClipAtPoint(c, pos, volume);
        }

        /// <summary>Non-positional UI sound.</summary>
        public static void Play2D(string name, float volume = 1f)
        {
            var c = Clip(name);
            if (c == null) return;
            if (source2D == null)
            {
                var g = new GameObject("Sfx2D");
                UnityEngine.Object.DontDestroyOnLoad(g);
                source2D = g.AddComponent<AudioSource>();
                source2D.spatialBlend = 0f;
            }
            source2D.PlayOneShot(c, volume);
        }
    }
}
