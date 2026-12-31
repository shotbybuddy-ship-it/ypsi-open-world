using System;
using UnityEngine;

namespace LilYpsi.Sound
{
    /// <summary>
    /// All sounds of driving, Yber and the menus, made with sums. Each is worked out once, when first needed,
    /// and handed over whole (no streaming), because that is what works in every browser.
    /// </summary>
    public static class SoundBank
    {
        const int Rate = 22050;
        const float Turn = Mathf.PI * 2f;

        static AudioClip idle, rev, road, screech, crash, click, test, offer, pickup, payout;

        /// <summary>An old four-cylinder engine standing still. Loops.</summary>
        public static AudioClip Idle => Get(ref idle, "Engine idle", () => Engine(26f, 0.55f, 7));
        /// <summary>The same engine working. Loops.</summary>
        public static AudioClip Rev => Get(ref rev, "Engine rev", () => Engine(62f, 0.9f, 13));
        /// <summary>Tyres and wind. Loops.</summary>
        public static AudioClip Road => Get(ref road, "Road", () => Loop(Hiss(2f, 0.10f, 3), 0.25f, 0.5f));
        /// <summary>Sliding tyres. Loops.</summary>
        public static AudioClip Screech => Get(ref screech, "Tyre screech", () =>
        {
            float[] hiss = Hiss(1.2f, 0.5f, 5), wobble = Hiss(1.2f, 0.004f, 9), s = new float[hiss.Length];
            float a = 0f, b = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                a += (1010f + wobble[i] * 900f) / Rate;
                b += (1390f + wobble[i] * 1300f) / Rate;
                s[i] = Mathf.Sin(a * Turn) * 0.5f + Mathf.Sin(b * Turn) * 0.35f + Mathf.Sin(a * Turn * 2f) * 0.12f + hiss[i] * 0.35f;
            }
            return Loop(s, 0.2f, 0.5f);
        });
        public static AudioClip Crash => Get(ref crash, "Crash", () =>
        {
            float[] low = Hiss(0.9f, 0.08f, 21), high = Hiss(0.9f, 0.7f, 22), s = new float[low.Length];
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate;
                float thump = Mathf.Sin(Turn * (95f * t - 60f * t * t)) * Mathf.Exp(-t * 11f), metal = 0f;
                foreach (float f in new[] { 523f, 811f, 1273f, 1987f }) metal += Mathf.Sin(Turn * f * t) * Mathf.Exp(-t * (6f + f / 160f));
                s[i] = thump * 0.9f + low[i] * 1.6f * Mathf.Exp(-t * 7f) + high[i] * 0.45f * Mathf.Exp(-t * 13f) + metal * 0.12f;
            }
            return Level(s, 0.9f);
        });
        public static AudioClip Click => Get(ref click, "Click", () => Notes(0.06f, 90f, 0.35f, (0f, 1650f)));
        /// <summary>For the Test Sound button.</summary>
        public static AudioClip Test => Get(ref test, "Test chime", () => Notes(1.3f, 3.6f, 0.7f, (0f, 523.25f), (0.14f, 659.25f), (0.28f, 783.99f), (0.42f, 1046.5f)));
        /// <summary>A new Yber request.</summary>
        public static AudioClip Offer => Get(ref offer, "Yber offer", () => Notes(0.9f, 6f, 0.6f, (0f, 880f), (0.13f, 1174.7f), (0.36f, 880f), (0.49f, 1174.7f)));
        /// <summary>The passenger is in the car.</summary>
        public static AudioClip Pickup => Get(ref pickup, "Yber pickup", () => Notes(0.6f, 7f, 0.55f, (0f, 587.3f), (0.12f, 880f)));
        /// <summary>Money.</summary>
        public static AudioClip Payout => Get(ref payout, "Yber payout", () => Notes(1.2f, 5f, 0.65f, (0f, 1318.5f), (0.07f, 1568f), (0.14f, 2093f), (0.30f, 2637f), (0.36f, 3136f)));

        static AudioClip Get(ref AudioClip clip, string name, Func<float[]> make)
        {
            if (clip != null) return clip;
            float[] samples = make();
            clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // Four bangs per round, none quite the same, and enough overtones for the speaker of a phone.
        static float[] Engine(float rounds, float bite, int seed)
        {
            int turns = Mathf.RoundToInt(rounds), length = Rate * 2; // a whole number of rounds in 2 seconds, so it loops
            float[] hiss = Hiss(2f, 0.16f, seed), s = new float[length];
            var uneven = new System.Random(seed);
            var push = new float[turns * 2 * 2];
            for (int i = 0; i < push.Length; i++) push[i] = 0.75f + (float)uneven.NextDouble() * 0.5f;
            for (int i = 0; i < length; i++)
            {
                float bangs = (float)i / length * push.Length, at = bangs % 1f, strong = push[(int)bangs % push.Length];
                float bang = Mathf.Exp(-at * 5f) * Mathf.Sin(at * Turn * 1.5f) + 0.5f * Mathf.Exp(-at * 7f) * Mathf.Sin(at * Turn * 4f) * bite + 0.3f * Mathf.Exp(-at * 9f) * Mathf.Sin(at * Turn * 9f) * bite;
                float x = bang * strong * 1.9f + hiss[i] * (0.25f + 0.6f * Mathf.Exp(-at * 4f)) * 0.5f;
                s[i] = x / (1f + Mathf.Abs(x) * 0.7f);
            }
            return Loop(s, 0f, 0.7f);
        }

        static float[] Notes(float seconds, float fade, float loud, params (float at, float pitch)[] notes)
        {
            var s = new float[Mathf.RoundToInt(seconds * Rate)];
            foreach ((float at, float pitch) in notes)
                for (int i = Mathf.RoundToInt(at * Rate); i < s.Length; i++)
                {
                    float t = (float)i / Rate - at, wave = Mathf.Sin(Turn * pitch * t) + 0.32f * Mathf.Sin(Turn * pitch * 2f * t) * Mathf.Exp(-t * 5f) + 0.12f * Mathf.Sin(Turn * pitch * 3.01f * t) * Mathf.Exp(-t * 9f);
                    s[i] += wave * Mathf.Exp(-t * fade) * Mathf.Clamp01(t * 400f);
                }
            for (int i = 0; i < 200 && i < s.Length; i++) s[s.Length - 1 - i] *= i / 200f; // ends without a click
            return Level(s, loud);
        }

        // Noise. Smooth 1 is a hiss, close to 0 a slow rumble.
        static float[] Hiss(float seconds, float smooth, int seed)
        {
            var random = new System.Random(seed);
            var s = new float[Mathf.RoundToInt(seconds * Rate)];
            float a = 0f, b = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                a += ((float)random.NextDouble() * 2f - 1f - a) * smooth;
                b += (a - b) * Mathf.Max(smooth, 0.3f);
                s[i] = b / Mathf.Sqrt(smooth);
            }
            return s;
        }

        // Blends the end into the start, so nothing is heard when it starts again.
        static float[] Loop(float[] s, float blend, float loud)
        {
            int n = Mathf.RoundToInt(blend * Rate);
            var looped = new float[s.Length - n];
            Array.Copy(s, looped, looped.Length);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                looped[i] = s[i] * Mathf.Sqrt(t) + s[looped.Length + i] * Mathf.Sqrt(1f - t);
            }
            return Level(looped, loud);
        }

        static float[] Level(float[] s, float loud)
        {
            float top = 0.0001f;
            foreach (float x in s) top = Mathf.Max(top, Mathf.Abs(x));
            for (int i = 0; i < s.Length; i++) s[i] *= loud / top;
            return s;
        }
    }
}
