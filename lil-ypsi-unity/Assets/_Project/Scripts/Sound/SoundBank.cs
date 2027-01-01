using System;
using UnityEngine;

namespace LilYpsi.Sound
{
    /// <summary>
    /// All sounds of the game. Engine, tyres, crashes, siren and alarm are real recordings. The chimes of Lil-Yber, gas, food
    /// and the menus are made with sums: each is worked out once, when first needed. Everything is handed over whole (no
    /// streaming), because that is what works in every browser.
    /// </summary>
    public static class SoundBank
    {
        const int Rate = 22050;
        const float Turn = Mathf.PI * 2f;

        static AudioClip click, test, offer, pickup, payout, pump, ding, lowFuel, meal, gunshot, punch, swing, reload, empty;

        static RealSounds real;
        static RealSounds Real => real != null ? real : real = Resources.Load<RealSounds>("RealSounds");

        // ---- Recorded, see ASSET_CREDITS.md ----

        /// <summary>A car engine standing still. Loops.</summary>
        public static AudioClip Idle => Real.idle;
        /// <summary>A car engine working hard. Loops.</summary>
        public static AudioClip Rev => Real.rev;
        /// <summary>Tyres and wind, from inside a car. Loops.</summary>
        public static AudioClip Road => Real.road;
        /// <summary>Sliding tyres. Loops.</summary>
        public static AudioClip Screech => Real.screech;
        /// <summary>One of a few crashes, so two in a row are not the same.</summary>
        public static AudioClip Crash => Real.crashes[UnityEngine.Random.Range(0, Real.crashes.Length)];
        /// <summary>An American police siren: the slow wail, and the quick yelp for when they are close. Both loop.</summary>
        public static AudioClip Wail => Real.wail;
        public static AudioClip Yelp => Real.yelp;
        /// <summary>The bell of a house alarm. Loops.</summary>
        public static AudioClip Alarm => Real.alarm;

        // ---- Made with sums ----

        public static AudioClip Click => Get(ref click, "Click", () => Notes(0.06f, 90f, 0.35f, (0f, 1650f)));
        /// <summary>For the Test Sound button.</summary>
        public static AudioClip Test => Get(ref test, "Test chime", () => Notes(1.3f, 3.6f, 0.7f, (0f, 523.25f), (0.14f, 659.25f), (0.28f, 783.99f), (0.42f, 1046.5f)));
        /// <summary>A new Yber request.</summary>
        public static AudioClip Offer => Get(ref offer, "Yber offer", () => Notes(0.9f, 6f, 0.6f, (0f, 880f), (0.13f, 1174.7f), (0.36f, 880f), (0.49f, 1174.7f)));
        /// <summary>The passenger is in the car.</summary>
        public static AudioClip Pickup => Get(ref pickup, "Yber pickup", () => Notes(0.6f, 7f, 0.55f, (0f, 587.3f), (0.12f, 880f)));
        /// <summary>Money.</summary>
        public static AudioClip Payout => Get(ref payout, "Yber payout", () => Notes(1.2f, 5f, 0.65f, (0f, 1318.5f), (0.07f, 1568f), (0.14f, 2093f), (0.30f, 2637f), (0.36f, 3136f)));

        /// <summary>A gas pump: a low hum with a soft tick for the meter. Loops.</summary>
        public static AudioClip Pump => Get(ref pump, "Gas pump", Humming);
        /// <summary>A full tank, or a gas can.</summary>
        public static AudioClip Ding => Get(ref ding, "Ding", () => Notes(0.9f, 5f, 0.5f, (0f, 1046.5f), (0.16f, 1396.9f)));
        /// <summary>Two soft beeps.</summary>
        public static AudioClip LowFuel => Get(ref lowFuel, "Low fuel", () => Notes(0.7f, 9f, 0.45f, (0f, 740f), (0.25f, 587.3f)));
        /// <summary>Order up.</summary>
        public static AudioClip Meal => Get(ref meal, "Order up", () => Notes(1.3f, 4f, 0.6f, (0f, 783.99f), (0.1f, 987.77f), (0.2f, 1174.7f), (0.34f, 1568f)));

        /// <summary>A pistol: a hard crack, a low thump, and a bit of echo from the street.</summary>
        public static AudioClip Gunshot => Get(ref gunshot, "Gunshot", () => Noise(0.55f, 11, 0.9f, (t, n, low) => n * Mathf.Exp(-t * 75f) + 1.5f * low * Mathf.Exp(-t * 20f) + 0.8f * Mathf.Sin(Turn * (62f + 90f * Mathf.Exp(-t * 40f)) * t) * Mathf.Exp(-t * 18f) + 0.22f * low * Mathf.Exp(-t * 6f)));
        /// <summary>A fist that lands.</summary>
        public static AudioClip Punch => Get(ref punch, "Punch", () => Noise(0.22f, 5, 0.9f, (t, n, low) => 0.35f * n * Mathf.Exp(-t * 130f) + 1.4f * low * Mathf.Exp(-t * 34f) + Mathf.Sin(Turn * (70f + 75f * Mathf.Exp(-t * 45f)) * t) * Mathf.Exp(-t * 26f)));
        /// <summary>A fist through the air.</summary>
        public static AudioClip Swing => Get(ref swing, "Swing", () => Noise(0.2f, 8, 0.35f, (t, n, low) => (0.25f * n + low) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.2f)), 2f)));
        /// <summary>The old magazine out, the new one in, and the slide. As long as Pistol.ReloadTime.</summary>
        public static AudioClip Reload => Get(ref reload, "Reload", () => Noise(1.45f, 3, 0.55f, (t, n, low) => Clack(t, n, 0.12f) + 0.7f * Clack(t, n, 0.2f) + Clack(t, n, 0.82f) + 0.9f * Clack(t, n, 1.2f) + Clack(t, n, 1.31f)));
        /// <summary>The pistol is empty.</summary>
        public static AudioClip Empty => Get(ref empty, "Empty", () => Noise(0.09f, 4, 0.4f, (t, n, low) => Clack(t, n, 0.005f)));

        static float Clack(float t, float noise, float at) => t < at ? 0f : (0.6f * noise + 0.5f * Mathf.Sin(Turn * 2100f * t) + 0.4f * Mathf.Sin(Turn * 940f * t)) * Mathf.Exp(-(t - at) * 120f);

        // "low" is the same noise without its high part. Always the same dice, so a sound is the same every time.
        static float[] Noise(float seconds, int seed, float loud, Func<float, float, float, float> shape)
        {
            var dice = new System.Random(seed);
            var s = new float[Mathf.RoundToInt(seconds * Rate)];
            float low = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float n = (float)dice.NextDouble() * 2f - 1f;
                low += (n - low) * 0.16f;
                s[i] = shape((float)i / Rate, n, low) * Mathf.Min(1f, (s.Length - i) / 200f);
            }
            return Level(s, loud);
        }

        // Exactly one second with whole numbers of waves, so the end runs into the beginning.
        static float[] Humming()
        {
            var s = new float[Rate];
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate, tick = Mathf.Repeat(t * 4f, 1f) / 4f;
                s[i] = (0.5f * Mathf.Sin(Turn * 60f * t) + 0.35f * Mathf.Sin(Turn * 120f * t) + 0.16f * Mathf.Sin(Turn * 241f * t)) * (0.85f + 0.15f * Mathf.Sin(Turn * 3f * t))
                       + 0.35f * Mathf.Sin(Turn * 1800f * tick) * Mathf.Exp(-tick * 120f);
            }
            return Level(s, 0.5f);
        }

        static AudioClip Get(ref AudioClip clip, string name, Func<float[]> make)
        {
            if (clip != null) return clip;
            float[] samples = make();
            clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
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

        static float[] Level(float[] s, float loud)
        {
            float top = 0.0001f;
            foreach (float x in s) top = Mathf.Max(top, Mathf.Abs(x));
            for (int i = 0; i < s.Length; i++) s[i] *= loud / top;
            return s;
        }
    }
}
