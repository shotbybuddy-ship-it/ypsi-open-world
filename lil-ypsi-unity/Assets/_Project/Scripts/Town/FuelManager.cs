using System;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Sound;
using LilYpsi.Streaming;
using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Town
{
    /// <summary>
    /// Gas in the game. Driving burns it, a Lil-Fill sells it (stop in a yellow box and hold E), a gas can brings
    /// some along, and Roadside Fuel comes to anybody who runs dry, also without cash. The rules are in FuelTank.
    /// Only the player's car needs gas.
    /// </summary>
    public class FuelManager : MonoBehaviour
    {
        public const int CanPrice = 25, RoadsidePrice = 30;
        public const float CanFuel = 30f, RoadsideFuel = 40f, FreeSplash = 15f, RoadsideTakes = 3.5f, CanBelow = 70f;
        const float Slow = 1.5f, StationReach = 13f, KioskReach = 8f, CarClose = 5f;

        [SerializeField] CityPlaces city;
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController car;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] Wallet wallet;
        [SerializeField] Supplies supplies;
        [SerializeField] JailManager jail;
        [SerializeField] GameSounds sounds;

        GetInAndOut.Offer offer, kiosk;
        AudioSource hum;
        float helpIn;

        public CityPlaces City => city;
        public FuelTank Tank => supplies.Tank;
        public PumpMeter Meter { get; } = new();
        public int Cans => supplies.Cans;
        /// <summary>The station whose pumps the car stands at, or null.</summary>
        public CityPlaces.Station AtPump { get; private set; }
        public bool Pumping { get; private set; }
        /// <summary>For staff: driving uses nothing. Never saved.</summary>
        public bool Infinite { get; set; }
        /// <summary>Somebody is on the way with gas.</summary>
        public bool HelpComing => helpIn > 0f;
        /// <summary>What G does right now: sells a can, pours one in, or nothing.</summary>
        public CanUse Can { get; private set; }
        public enum CanUse { Nothing, Buy, Pour }
        public event Action<string, bool> Said;

        void Awake()
        {
            offer = new GetInAndOut.Offer { order = 1 };
            kiosk = new GetInAndOut.Offer { order = 0, word = "Buy can", words = $"E  Buy a gas can   ${CanPrice}", accept = UseCan };
            hum = gameObject.AddComponent<AudioSource>();
            (hum.playOnAwake, hum.loop, hum.spatialBlend, hum.volume) = (false, true, 0f, 0.28f);
        }

        void Start()
        {
            hum.clip = SoundBank.Pump;
            Loudness.Follow(hum, Channel.Sfx);
            Tank.Low += left =>
            {
                Said?.Invoke(left > 10 ? $"Low on gas: {left}%. Look for a Lil-Fill on the map" : $"Almost empty: {left}% left!", false);
                sounds.Play(SoundBank.LowFuel, 0.5f);
            };
            Tank.RanDry += () => Said?.Invoke(Cans > 0 ? "Out of gas! Roll to a stop, you have a gas can" : "Out of gas! Roll to a stop, help is one call away", false);
        }

        void OnDisable() { if (Pumping) PutBack(); }

        bool Locked => streamer.Covered || jail.Arriving || jail.State == Custody.Jailed;
        bool Stopped => Mathf.Abs(car.ForwardSpeed) < Slow;

        void Update()
        {
            if (Controls.InMenu || Locked)
            {
                if (Pumping) PutBack();
                (AtPump, Can) = (null, CanUse.Nothing);
                player.Offers(this, null);
                return;
            }
            Vector3 here = player.Current.position;
            if (!player.Walking && !(Infinite && !Tank.Dry))
            {
                // Gas against the way it rolls is the brake.
                float gas = car.Throttle * car.ForwardSpeed < -0.5f ? 0f : car.Throttle;
                Tank.Burn(Time.deltaTime, gas, car.ForwardSpeed, car.TopSpeed);
            }
            car.EnginePower = Tank.Power;

            AtPump = player.Walking ? null : Array.Find(city.stations, s => s.InZone(here));
            if (Pumping) Pump();
            if (HelpComing) Help(Time.deltaTime);
            bool station = Array.Exists(city.stations, s => s.IsNear(here, StationReach));
            bool carHere = !player.Walking || Vector3.Distance(here, car.transform.position) < CarClose;
            Can = station && Cans < Supplies.MostCans && !(Tank.Dry && Cans > 0) ? CanUse.Buy : Cans > 0 && Tank.Level <= CanBelow && carHere && Stopped ? CanUse.Pour : CanUse.Nothing;
            if (Controls.GasCan.WasPressedThisFrame()) UseCan();
            player.Offers(this, OfferNow(here));
        }

        GetInAndOut.Offer OfferNow(Vector3 here)
        {
            if (player.Walking) return Can == CanUse.Buy && Array.Exists(city.stations, s => s.IsNear(here, KioskReach)) ? kiosk : null;
            if (Pumping) { (offer.word, offer.accept) = ("Pump", PickUp); offer.words = "Let go of E to stop"; return offer; }
            if (AtPump != null && Tank.Level < 99.5f && (Meter.HasCredit || wallet.CanPay(1)))
            {
                (offer.word, offer.accept) = ("Pump", PickUp);
                offer.words = $"Hold E  Fill up   ${Meter.PriceToFill(Tank, AtPump.fullPrice)}";
                return offer;
            }
            if (!Tank.Dry) return null;
            if (HelpComing) { (offer.word, offer.accept) = ("Exit", null); offer.words = $"Roadside Fuel is pulling up...  {Mathf.CeilToInt(helpIn)}"; return offer; }
            if (Cans > 0) { (offer.word, offer.accept) = ("Pour", Pour); offer.words = "E  Pour in your gas can"; return offer; }
            (offer.word, offer.accept) = ("Call", CallHelp);
            offer.words = wallet.CanPay(RoadsidePrice) ? $"E  Call Roadside Fuel   ${RoadsidePrice}" : $"E  Call Roadside Fuel   (free {FreeSplash:0}% splash)";
            return offer;
        }

        // ---- At the pump ----

        void PickUp()
        {
            if (Pumping || AtPump == null) return;
            Pumping = true;
            Meter.PickUp();
            if (!hum.isPlaying) hum.Play();
        }

        void Pump()
        {
            if (AtPump == null || !Stopped || !Controls.Use.IsPressed()) { PutBack(); return; }
            if (Meter.Run(Tank, AtPump.fullPrice, Time.deltaTime, wallet.TryPay)) return;
            bool full = Tank.Level >= FuelTank.Full;
            PutBack();
            Said?.Invoke(full ? $"Full tank!  ${Meter.Paid}" : "That was your last dollar", full);
            if (full) sounds.Play(SoundBank.Ding, 0.6f);
        }

        void PutBack()
        {
            Pumping = false;
            hum.Stop();
            supplies.Save();
        }

        // ---- Gas cans ----

        /// <summary>G, the button on the screen, or the kiosk: buys a can at a station, or pours one in.</summary>
        public void UseCan()
        {
            if (Can == CanUse.Pour) Pour();
            else if (Can == CanUse.Buy) Buy();
        }

        void Buy()
        {
            if (Cans >= Supplies.MostCans) return;
            if (!wallet.TryPay(CanPrice)) { Said?.Invoke($"A gas can is ${CanPrice}", false); return; }
            supplies.AddCan();
            Said?.Invoke($"Gas can in the trunk ({Cans} of {Supplies.MostCans}). G pours it in", true);
            sounds.Play(SoundBank.Ding, 0.6f);
        }

        void Pour()
        {
            if (!supplies.TakeCan()) return;
            Fill(CanFuel);
            Said?.Invoke($"+{CanFuel:0}% gas from your can", true);
        }

        void Fill(float percent)
        {
            Tank.Add(percent);
            car.EnginePower = Tank.Power;
            helpIn = 0f;
            supplies.Save();
            sounds.Play(SoundBank.Ding, 0.6f);
        }

        // ---- Nobody is ever stranded ----

        void CallHelp()
        {
            if (Tank.Dry && !HelpComing) helpIn = RoadsideTakes;
        }

        // The cash is only taken when the gas is in, so closing the game in between costs nothing.
        void Help(float seconds)
        {
            if (!Tank.Dry) { helpIn = 0f; return; }
            helpIn -= seconds;
            if (helpIn > 0f) return;
            bool paid = wallet.TryPay(RoadsidePrice);
            Fill(paid ? RoadsideFuel : FreeSplash);
            Said?.Invoke(paid ? $"Roadside Fuel: +{RoadsideFuel:0}% for ${RoadsidePrice}" : $"Roadside Fuel: a free {FreeSplash:0}% to get you to a Lil-Fill", true);
        }
    }
}
