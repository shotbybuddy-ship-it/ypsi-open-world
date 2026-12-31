using System;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>The first sounds of the game, made with sums instead of files: a siren and a house alarm.</summary>
    public static class Noises
    {
        const int Rate = 22050;
        static AudioClip siren, alarm;

        /// <summary>Goes up and down slowly. Loops without a click.</summary>
        public static AudioClip Siren => siren != null ? siren : siren = Make("Siren", 4f, t => 900f - 340f * Mathf.Cos(t / 4f * 2f * Mathf.PI), _ => 0.5f);
        /// <summary>Two notes, over and over.</summary>
        public static AudioClip Alarm => alarm != null ? alarm : alarm = Make("House alarm", 0.6f, t => t < 0.3f ? 1950f : 1500f, t => Mathf.Repeat(t, 0.3f) < 0.25f ? 0.5f : 0f);

        static AudioClip Make(string name, float seconds, Func<float, float> pitch, Func<float, float> loud)
        {
            var samples = new float[Mathf.RoundToInt(Rate * seconds)];
            float phase = 0f, level = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                phase += pitch(t) / Rate;
                level = Mathf.Lerp(level, loud(t), 0.02f); // no clicks
                float wave = Mathf.Sin(phase * 2f * Mathf.PI);
                samples[i] = level * (wave + 0.3f * Mathf.Sin(phase * 6f * Mathf.PI)) * 0.7f;
            }
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
