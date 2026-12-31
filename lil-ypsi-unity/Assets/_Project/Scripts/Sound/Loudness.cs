using LilYpsi.Core;
using UnityEngine;

namespace LilYpsi.Sound
{
    public enum Channel { Sfx, Sirens }

    /// <summary>
    /// Keeps one sound as loud as the sliders in Settings say. The volume it had when this was added is what
    /// it gets with all sliders at 100%.
    /// </summary>
    public class Loudness : MonoBehaviour
    {
        AudioSource source;
        Channel channel;
        float full;

        /// <summary>0 to 1: the master slider times the slider of this kind of sound. 0 when muted.</summary>
        public static float Of(Channel channel) =>
            GameSettings.Muted ? 0f : GameSettings.MasterVolume / 100f * (channel == Channel.Sirens ? GameSettings.SirenVolume : GameSettings.SfxVolume) / 100f;

        public static void Follow(AudioSource source, Channel channel)
        {
            var follower = source.gameObject.AddComponent<Loudness>();
            (follower.source, follower.channel, follower.full) = (source, channel, source.volume);
            GameSettings.Changed += follower.Apply;
            follower.Apply();
        }

        void OnDestroy() => GameSettings.Changed -= Apply;
        void Apply() => source.volume = full * Of(channel);
    }
}
