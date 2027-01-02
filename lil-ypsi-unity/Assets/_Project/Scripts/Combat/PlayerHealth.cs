using System;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Streaming;
using UnityEngine;

namespace LilYpsi.Combat
{
    /// <summary>
    /// The player's HP. Anything can call Heal and Damage: food, officers, other players. At 0 the player falls down, and a
    /// moment later wakes up at the closest Lil-YATA stop with full HP, no stars, and a small clinic fee less. In jail it is the yard.
    /// Only somebody on foot can be hurt.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, Controls.IHandsOff
    {
        [SerializeField] GetInAndOut player;
        [SerializeField] WalkingPerson person;
        [SerializeField] PersonBody body;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] WantedManager wanted;
        [SerializeField] PoliceDispatch dispatch;
        [SerializeField] JailManager jail;
        [SerializeField] Wallet wallet;
        [SerializeField] CityHubs city;
        [Tooltip("What the clinic asks. Somebody with less pays what they have.")]
        [SerializeField] int clinicFee = 40;

        /// <summary>Seconds on the ground, and seconds after waking up in which nothing hurts.</summary>
        public const float DownFor = 3.8f, SafeFor = 3f;

        readonly Health health = new();
        float wakeAt, safeUntil;
        bool holding;

        public float Level => health.Level;
        public float Most => health.Most;
        /// <summary>0 to 1.</summary>
        public float Part => health.Part;
        /// <summary>Knocked out, until the player wakes up again.</summary>
        public bool Down => health.Down;
        public int ClinicFee => clinicFee;
        /// <summary>Nothing hurts while the player flies the Drone Cam, because the body cannot defend itself.</summary>
        public bool Safe { get; set; }
        public bool CanBeHurt => !Safe && player.Walking && !Down && !streamer.Covered && !jail.Arriving && Time.time >= safeUntil;

        /// <summary>HP that came (or went, when negative).</summary>
        public event Action<float> Changed;
        /// <summary>Hit by something: what, and which way it pushes.</summary>
        public event Action<HitKind, Vector3> Hurt;
        /// <summary>Knocked out: by the police or not, and where the player wakes up.</summary>
        public event Action<bool, string> WentDown;
        /// <summary>Back on their feet, with the fee that was paid.</summary>
        public event Action<int> WokeUp;

        void Awake() => health.Changed += by => Changed?.Invoke(by);

        /// <summary>For food, drinks and first aid. Returns how much it really gave.</summary>
        public float Heal(float amount) => health.Heal(amount);

        /// <summary>For anything that hurts. Returns how much it really took: nothing in a car, on the ground, or just after waking up.</summary>
        /// <param name="police">Then the words on the screen are different.</param>
        public float Damage(float amount, bool police = false)
        {
            if (!CanBeHurt) return 0f;
            float took = health.Damage(amount);
            if (health.Down) FallDown(police);
            return took;
        }

        /// <summary>A punch or a bullet: damage, a flinch, and a push backwards.</summary>
        /// <param name="amount">Instead of what this kind of hit usually does.</param>
        public float Take(HitKind kind, Vector3 way, float strength = 1f, bool police = false, float? amount = null)
        {
            if (!CanBeHurt) return 0f;
            person.Push(way * Hits.Push(kind));
            body.Flinch(way, kind == HitKind.Elbow ? 1.4f : 1f);
            Hurt?.Invoke(kind, way);
            return Damage((amount ?? Hits.Damage(kind)) * Mathf.Clamp01(strength), police);
        }

        CityHubs.Hub Closest()
        {
            CityHubs.Hub best = city.hubs[0];
            foreach (CityHubs.Hub hub in city.hubs) if ((hub.stop - player.Outside).sqrMagnitude < (best.stop - player.Outside).sqrMagnitude) best = hub;
            return best;
        }

        void FallDown(bool police)
        {
            wakeAt = Time.time + DownFor;
            body.Down = true;
            Hold(true);
            Forget();
            WentDown?.Invoke(police, jail.State == Custody.Jailed ? "the yard" : Closest().name);
        }

        // Nobody is after somebody who lies on the ground.
        void Forget()
        {
            wanted.Level.KeepAtLeast(0);
            wanted.Clear();
        }

        // Hands off while down, like during an arrest.
        void Hold(bool on)
        {
            if (holding == on) return;
            holding = on;
            wanted.KnockedOut = on;
            Controls.SetMenu(this, on);
        }

        // Not a coroutine: whatever happens in the meantime, the next frame still wakes the player up.
        void Update()
        {
            if (!Down) return;
            bool moved = !player.Walking; // staff brought the player somewhere, in the car
            if (!moved && Time.time < wakeAt) return;
            WakeUp(!moved);
        }

        void WakeUp(bool go)
        {
            int fee = Mathf.Min(clinicFee, wallet.Cash);
            if (fee > 0 && !wallet.TryPay(fee)) fee = 0;
            Hold(false);
            Forget();
            body.Down = false;
            health.Refill();
            safeUntil = Time.time + SafeFor;
            if (go && jail.State == Custody.Jailed) jail.BackToYard();
            else if (go)
            {
                CityHubs.Hub to = Closest();
                dispatch.StandDown();
                var road = new MapManifest.Spot { name = to.name, x = to.car.x, y = to.car.y, z = to.car.z, facing = to.carFacing };
                streamer.JumpOnFoot(road, to.stop, Quaternion.LookRotation(new Vector3(to.car.x - to.stop.x, 0f, to.car.z - to.stop.z)).eulerAngles.y);
            }
            WokeUp?.Invoke(fee);
        }

        void OnDisable() { if (holding) Hold(false); }
    }
}
