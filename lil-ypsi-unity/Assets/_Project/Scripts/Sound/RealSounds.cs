using UnityEngine;

namespace LilYpsi.Sound
{
    /// <summary>The recorded sounds in Assets/Audio/Real, filled in by Lil Ypsi > Set Up The Recorded Sounds. Use them through SoundBank.</summary>
    public class RealSounds : ScriptableObject
    {
        public AudioClip idle, rev, road, screech, wail, yelp, alarm;
        public AudioClip[] crashes;
    }
}
