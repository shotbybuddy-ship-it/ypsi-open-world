using System;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Creator;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Net;
using LilYpsi.Town;
using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using UnityEngine;

namespace LilYpsi.Admin
{
    /// <summary>
    /// Everything the staff menu can do. What is about our own player happens here. What is about other players goes to the
    /// relay, which checks for itself that we are staff. Nothing works before the PIN was right.
    /// </summary>
    public class AdminActions : MonoBehaviour
    {
        public const int CashGift = 1000;
        /// <summary>Hours of the buttons Dawn, Afternoon, Dusk and Night.</summary>
        public static readonly (string name, float hour)[] Moments = { ("Dawn", 6.6f), ("Afternoon", 14f), ("Dusk", 20.2f), ("Night", 23.5f) };

        [SerializeField] Multiplayer net;
        [SerializeField] CarController car;
        [SerializeField] Gps gps;
        [SerializeField] Wallet wallet;
        [SerializeField] WantedManager wanted;
        [SerializeField] JailManager jail;
        [SerializeField] FuelManager fuel;
        [SerializeField] Supplies supplies;
        [SerializeField] DroneCam drone;
        [SerializeField] CleanFeed feed;
        [Tooltip("Made by Lil Ypsi > Make Bus Stops.")]
        [SerializeField] CityHubs city;

        readonly List<(string name, Vector2 at)> places = new();

        public AdminAccess Access { get; private set; }
        public Multiplayer Net => net;
        /// <summary>The neighborhoods first, then the landmarks.</summary>
        public IReadOnlyList<(string name, Vector2 at)> Places
        {
            get
            {
                if (places.Count > 0) return places;
                foreach (CityHubs.Hub hub in city.hubs) places.Add((hub.name, new Vector2(hub.car.x, hub.car.z)));
                foreach (CityMap.Place place in gps.Map.places)
                    if (place.kind is CityMap.PlaceKind.Landmark or CityMap.PlaceKind.Police or CityMap.PlaceKind.Transit && !places.Exists(p => p.name == place.name)) places.Add((place.name, place.at));
                return places;
            }
        }
        /// <summary>What happened, good or bad.</summary>
        public event Action<string, bool> Said;

        // After Multiplayer, which is first.
        void Awake()
        {
            Access = new AdminAccess(net.Relay, () => Time.realtimeSinceStartupAsDouble);
            net.Relay.AdminAnswered += (ok, words) => Said?.Invoke(words, ok);
            net.Relay.Brought += (_, _, who) => Said?.Invoke($"{who} brought you here", true);
            Access.Changed += () =>
            {
                if (Access.Ready) return;
                fuel.Infinite = false;
                drone.Leave();
                CityClock.StopFilming();
            };
        }

        bool May => Access.Ready;
        bool Done(string words) { Said?.Invoke(words, true); return true; }
        bool No(string words) { Said?.Invoke(words, false); return false; }

        // ---- Player and testing ----

        public bool Teleport(int place) => May && Go(Places[place].at, Places[place].name);
        public bool TeleportToPin() => May && (gps.Goal is Vector2 pin ? Go(pin, "your GPS pin") : No("Put a pin on the map first (M)"));

        bool Go(Vector2 at, string name, float? facing = null)
        {
            if (jail.Arriving) return No("Wait until the YPD is done with you");
            if (jail.State == Custody.Jailed) jail.Pardon(); // walking out would count as breaking out
            net.GoTo(at, facing);
            return Done("You are at " + name);
        }

        public bool GiveCash()
        {
            if (!May) return false;
            wallet.Earn(CashGift);
            return Done($"+${CashGift:N0}");
        }

        public bool FillTank()
        {
            if (!May) return false;
            fuel.Tank.Add(FuelTank.Full);
            supplies.Save();
            return Done("The tank is full");
        }

        public bool InfiniteFuel => fuel.Infinite;
        public bool ToggleInfiniteFuel()
        {
            if (!May) return false;
            fuel.Infinite = !fuel.Infinite;
            return Done(fuel.Infinite ? "The tank never gets empty now" : "Gas is normal again");
        }

        public int Stars => wanted.Stars;
        public bool SetStars(int stars)
        {
            if (!May) return false;
            if (jail.State == Custody.Jailed || jail.Arriving) return No("No stars in jail");
            if (jail.State == Custody.OnTheRun && stars < wanted.Level.Lowest) return No("The ankle monitor keeps the stars. Clear it first");
            wanted.Clear();
            if (stars > 0) { wanted.OffDuty(); wanted.Level.Restore(stars); }
            return Done(stars == 0 ? "The YPD forgot about you" : $"{stars} {(stars == 1 ? "star" : "stars")}: the YPD is looking for you");
        }

        public bool ClearJail()
        {
            if (!May) return false;
            return jail.Pardon() ? Done("You are a free person") : No(jail.Arriving ? "Wait until you are in the yard" : "No jail and no ankle monitor");
        }

        public bool RefillStamina()
        {
            if (!May) return false;
            supplies.Energy.Refill();
            supplies.Save();
            return Done("Your stamina is full");
        }

        public bool FixCar()
        {
            if (!May) return false;
            car.Upright();
            return Done("Your car is back on its wheels");
        }

        // ---- World ----

        public bool SetTime(float hour)
        {
            if (!May) return false;
            CityClock.StopFilming(); // or nothing would seem to happen
            if (net.Online) return net.Relay.SetTime(hour); // the relay answers and tells everybody
            CityClock.Set(hour, CityClock.Day + (hour < CityClock.Hour ? 1 : 0));
            return Done("It is " + CityClock.Words);
        }

        // ---- Filming: only on our own screen ----

        public DroneCam Drone => drone;
        public CleanFeed Feed => feed;

        /// <summary>Another hour on our own screen. Everybody else keeps the time of the city.</summary>
        public bool FilmTime(float hour)
        {
            if (!May) return false;
            CityClock.Film(Mathf.Min(hour, 23.98f));
            return true;
        }

        public bool ToggleFreeze()
        {
            if (!May) return false;
            CityClock.Freeze(!CityClock.Frozen);
            return Done(CityClock.Frozen ? $"The light stays as it is at {CityClock.Words}" : "The time goes on from here");
        }

        public bool BackToCityTime()
        {
            if (!May) return false;
            CityClock.StopFilming();
            return Done("Back to the time of the city: " + CityClock.Words);
        }

        /// <summary>Takes off, or lands again.</summary>
        public bool ToggleDrone()
        {
            if (!May) return false;
            if (drone.Flying) { drone.Leave(); return Done("The drone is back"); }
            return drone.Trouble is string why ? No(why) : drone.TakeOff();
        }

        public bool ToggleFeed()
        {
            if (!May) return false;
            feed.Set(!feed.On);
            return Done(!feed.On ? "Everything shows again" : GameSettings.TouchControls ? "Clean picture when you close this. Tap to go back" : "Clean picture when you close this. H to go back");
        }

        // ---- Players ----

        public bool Goto(int id)
        {
            if (!May || !net.Relay.Peers.TryGetValue(id, out Peer peer)) return false;
            if (peer.track.Count == 0) return No($"{peer.look.name} is still picking a place to start");
            PlayerState there = peer.track.Latest;
            return Go(Gps.Flat(there.at), peer.look.name, there.turn.y);
        }

        public bool Bring(int id) => May && net.Relay.Bring(id);
        public bool Kick(int id) => May && net.Relay.Kick(id);
        public bool Announce(string words) => May && (net.Online ? net.Relay.Announce(words) : No("Nobody else is here"));
    }
}
