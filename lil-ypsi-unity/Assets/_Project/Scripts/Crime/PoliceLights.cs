using LilYpsi.Sound;
using LilYpsi.World;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// The light bar and the siren of a cruiser. Our own cruisers and those of other players use the same one, so they
    /// look and sound the same for everybody.
    /// </summary>
    public class PoliceLights
    {
        readonly Renderer red, blue;
        readonly Material redOn, redOff, blueOn, blueOff;
        readonly AudioSource siren;
        readonly CityLight redBeam, blueBeam;
        float blink, otherSirenAt;

        public PoliceLights(Renderer red, Renderer blue, Material redOn, Material redOff, Material blueOn, Material blueOff, AudioSource siren, CityLight redBeam, CityLight blueBeam)
        {
            (this.red, this.blue, this.redOn, this.redOff, this.blueOn, this.blueOff) = (red, blue, redOn, redOff, blueOn, blueOff);
            (this.siren, this.redBeam, this.blueBeam) = (siren, redBeam, blueBeam);
            siren.clip = SoundBank.Wail;
            siren.loop = true;
            Loudness.Follow(siren, Channel.Sirens);
        }

        public bool Red => red.sharedMaterial == redOn;
        public bool Blue => blue.sharedMaterial == blueOn;
        public bool SirenOn => siren.isPlaying;

        /// <param name="bright">On a case: quick and bright. Otherwise a slow, soft patrol light.</param>
        /// <param name="sound">The siren too. It is off once the officer has stepped out.</param>
        /// <param name="yelp">The quick siren, once they are on somebody's bumper.</param>
        public void Show(float dt, bool bright, bool sound, bool yelp)
        {
            blink += dt * (bright ? 5.5f : 0.9f);
            bool one = Mathf.Repeat(blink, 2f) < 1f;
            Material r = one ? redOn : redOff, b = one ? blueOff : blueOn;
            if (red.sharedMaterial != r) red.sharedMaterial = r;
            if (blue.sharedMaterial != b) blue.sharedMaterial = b;
            float strength = bright ? 3.2f : 0.7f;
            redBeam.Strength = one ? strength : 0f;
            blueBeam.Strength = one ? 0f : strength;
            AudioClip wants = yelp ? SoundBank.Yelp : SoundBank.Wail;
            if (siren.clip != wants && Time.time > otherSirenAt) (siren.clip, otherSirenAt) = (wants, Time.time + 5f); // this stops it
            if (sound != siren.isPlaying) { if (sound) siren.Play(); else siren.Stop(); }
        }

        public void Pause() { if (siren.isPlaying) siren.Pause(); }
    }
}
