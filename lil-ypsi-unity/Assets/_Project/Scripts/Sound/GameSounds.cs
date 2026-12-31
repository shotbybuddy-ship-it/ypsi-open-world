using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.Player;
using LilYpsi.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.Sound
{
    /// <summary>
    /// Plays the sounds that come from nowhere in the world: Yber, buttons and the test chime. Also gives the
    /// player's car its sounds, and makes sure somebody listens.
    /// </summary>
    public class GameSounds : MonoBehaviour
    {
        [SerializeField] YberJobs jobs;
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController car;
        [Tooltip("Has its own chime, so it does not click.")]
        [SerializeField] Button testButton;

        AudioSource voice;
        YberStage before;

        public CarSounds Car { get; private set; }
        /// <summary>The last sound played here. For the tests.</summary>
        public AudioClip Last { get; private set; }

        void Start()
        {
            SomebodyListens();
            voice = gameObject.AddComponent<AudioSource>();
            (voice.playOnAwake, voice.spatialBlend) = (false, 0f);
            Car = car.gameObject.AddComponent<CarSounds>();
            Car.Begin(car, player);
            jobs.Shift.Changed += Yber;
            jobs.Shift.Paid += _ => Play(SoundBank.Payout, 0.75f);
            foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include))
                if (button == testButton) button.onClick.AddListener(() => Play(SoundBank.Test, 0.9f));
                else button.onClick.AddListener(() => Play(SoundBank.Click, 0.5f));
        }

        static void SomebodyListens()
        {
            foreach (AudioListener one in FindObjectsByType<AudioListener>()) if (one.isActiveAndEnabled) return;
            if (!Camera.main.TryGetComponent(out AudioListener ears)) ears = Camera.main.gameObject.AddComponent<AudioListener>();
            ears.enabled = true;
        }

        void Yber()
        {
            YberStage now = jobs.Shift.Stage;
            if (now == before) return;
            before = now;
            if (now == YberStage.OfferPending) Play(SoundBank.Offer, 0.7f);
            else if (now == YberStage.PassengerOnBoard) Play(SoundBank.Pickup, 0.7f);
        }

        /// <summary>Volume 0 to 1, before the sliders in Settings.</summary>
        public void Play(AudioClip clip, float volume)
        {
            Last = clip;
            float loud = volume * Loudness.Of(Channel.Sfx);
            if (loud > 0f) voice.PlayOneShot(clip, loud);
        }
    }
}
