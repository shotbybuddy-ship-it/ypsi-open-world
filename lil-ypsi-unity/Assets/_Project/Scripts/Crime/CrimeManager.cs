using System;
using LilYpsi.Core;
using LilYpsi.Player;
using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// Robbing houses in the game: E at a marked door goes in, and what is taken inside is cash or hot goods. A fence
    /// buys the goods. The rules are in Burglaries, and walking in and out is in HouseVisits.
    /// </summary>
    public class CrimeManager : MonoBehaviour, ICrime
    {
        [SerializeField] CrimeSpots city;
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController car;
        [SerializeField] Wallet wallet;
        [SerializeField] WantedManager wanted;
        [SerializeField] PoliceDispatch dispatch;
        [SerializeField] JailManager jail;
        [SerializeField] HouseVisits visits;
        [SerializeField] AudioSource alarm;
        [Tooltip("The light at a door and at a fence. Copied for each.")]
        [SerializeField] Renderer doorLight, stopLight;
        [SerializeField] Color doorColour = new(1f, 0.62f, 0.1f), fenceColour = new(0.25f, 0.9f, 0.5f), cutColour = new(1f, 0.3f, 0.3f);

        const float DoorReach = 2.8f, LightFrom = 140f, StopLightFrom = 260f, AlarmFor = 22f;
        public const float StopReach = 7f;
        static readonly int Colour = Shader.PropertyToID("_Color");

        GetInAndOut.Offer rob, sell;
        Renderer[] doors, stops;
        float alarmUntil;
        int alarmHouse;
        bool caught;

        public Burglaries Heist { get; private set; }
        public HouseVisits Visits => visits;
        /// <summary>The game goes on and the player is not in jail.</summary>
        public bool Open => wanted.Running && jail.State != Custody.Jailed && !jail.Arriving;
        public CrimeSpots City => city;
        public int HotGoods => Heist.HotGoods;
        public bool AlarmRinging => Time.time < alarmUntil;
        public Color DoorColour => doorColour;
        public Color FenceColour => fenceColour;
        public Color CutColour => cutColour;
        /// <summary>The door the player stands at, or -1.</summary>
        public int AtDoor { get; private set; } = -1;
        /// <summary>The fence the player is at, or -1.</summary>
        public int AtFence { get; private set; } = -1;
        public event Action<string, bool> Said;
        /// <summary>A house alarm goes off.</summary>
        public event Action AlarmTripped;
        /// <summary>No alarm, but a neighbor saw it and called the police after the robbery.</summary>
        public event Action Reported;

        void Awake()
        {
            Heist = new Burglaries(city.houses.Length);
            Heist.AlarmTripped += house =>
            {
                Ring(house);
                wanted.Offend(Offence.HouseAlarm, city.houses[house].door); // the porch, never the rooms below
                AlarmTripped?.Invoke();
            };
            Heist.Grabbed += Pay;
            Heist.Done += Report;
            rob = new GetInAndOut.Offer { word = "Enter", order = 2, accept = Begin };
            sell = new GetInAndOut.Offer { word = "Sell", order = 2, accept = Sell };
            alarm.clip = LilYpsi.Sound.SoundBank.Alarm;
            alarm.loop = true;
            LilYpsi.Sound.Loudness.Follow(alarm, LilYpsi.Sound.Channel.Sirens);

            doors = Array.ConvertAll(city.houses, h => Light(doorLight, h.door, doorColour));
            stops = new Renderer[city.fences.Length + city.cutOffs.Length];
            for (int i = 0; i < stops.Length; i++)
                stops[i] = i < city.fences.Length ? Light(stopLight, city.fences[i].road, fenceColour) : Light(stopLight, city.cutOffs[i - city.fences.Length].road, cutColour);
            doorLight.gameObject.SetActive(false);
            stopLight.gameObject.SetActive(false);
        }

        Renderer Light(Renderer from, Vector3 at, Color colour)
        {
            Renderer light = Instantiate(from, at, Quaternion.identity, transform);
            var paint = new MaterialPropertyBlock();
            paint.SetColor(Colour, colour);
            light.SetPropertyBlock(paint);
            light.gameObject.SetActive(false);
            return light;
        }

        void Begin() { if (AtDoor >= 0) visits.Enter(AtDoor); }

        /// <summary>A house alarm that everybody around can hear. Also for the one another player set off.</summary>
        public void Ring(int house) => (alarmHouse, alarmUntil) = (house, Time.time + AlarmFor);

        /// <summary>News for the player, good or bad.</summary>
        public void Tell(string words, bool good) => Said?.Invoke(words, good);

        void Pay(int which, Loot got)
        {
            if (!got.IsGoods) wallet.Earn(got.value);
            Said?.Invoke(got.IsGoods ? $"Hot goods worth ${got.value}. Find a fence!" : $"${got.value} cash", true);
        }

        void Report(Haul haul)
        {
            if (caught) return;
            Vector3 door = city.houses[haul.house].door;
            if (haul.alarmed) wanted.Offend(Offence.AlarmedBurglary, door);
            else
            {
                // Every robbery brings the police. Without an alarm they only hear of it once the thief is out.
                wanted.Offend(dispatch.InSight ? Offence.BurglarySeen : Offence.Burglary, door);
                Reported?.Invoke();
            }
        }

        void Sell()
        {
            if (AtFence < 0 || HotGoods == 0 || dispatch.InSight && wanted.Stars > 0) return;
            int worth = Heist.TakeGoods();
            wallet.Earn(worth);
            Said?.Invoke($"Sold for ${worth}. You were never here.", true);
        }

        public int Confiscate()
        {
            caught = true;
            Heist.Leave();
            caught = false;
            alarmUntil = 0f;
            return Heist.TakeGoods();
        }

        void Update()
        {
            bool run = Open;
            Vector3 here = player.Current.position;
            ShowLights(here, run);
            bool ring = AlarmRinging && wanted.Running;
            if (ring) alarm.transform.position = visits.House == alarmHouse ? visits.FloorOf(alarmHouse) + new Vector3(0f, 2.4f, 4f) : city.houses[alarmHouse].door + Vector3.up * 2.5f;
            if (alarm.isPlaying != ring) { if (ring) alarm.Play(); else alarm.Pause(); }
            if (!run)
            {
                (AtDoor, AtFence) = (-1, -1);
                player.Offers(this, null);
                return;
            }
            AtDoor = player.Walking ? Array.FindIndex(city.houses, h => Near(here, h.door, DoorReach)) : -1;
            Heist.Tick(Time.deltaTime);
            AtFence = Array.FindIndex(city.fences, f => Near(here, f.road, StopReach) || Near(here, f.curb, 3f));
            player.Offers(this, OfferNow());
        }

        GetInAndOut.Offer OfferNow()
        {
            bool watched = dispatch.InSight && wanted.Stars > 0;
            if (AtDoor >= 0)
            {
                bool open = Heist.IsOpen(AtDoor);
                rob.words = !open ? $"This house was just robbed. Try again in {Mathf.CeilToInt(Heist.WaitFor(AtDoor) / 60f)} min" : watched ? "Not while the cops are watching!" : $"E  Enter house   ({city.houses[AtDoor].toughness})";
                rob.accept = open && !watched ? Begin : null;
                return rob;
            }
            if (AtFence < 0) return null;
            sell.words = HotGoods == 0 ? "Shady Fence: bring hot goods" : watched ? "Not while the cops are watching!" : $"E  Sell hot goods   ${HotGoods}";
            sell.accept = HotGoods > 0 && !watched ? Sell : null;
            return sell;
        }

        void ShowLights(Vector3 here, bool run)
        {
            for (int i = 0; i < doors.Length; i++) Show(doors[i], run && Heist.IsOpen(i) && Near(here, city.houses[i].door, LightFrom));
            for (int i = 0; i < stops.Length; i++)
            {
                bool fence = i < city.fences.Length;
                Show(stops[i], run && (fence ? HotGoods > 0 : jail.State == Custody.OnTheRun && !jail.Sentence.Cut) && Near(here, stops[i].transform.position, StopLightFrom));
                // A tall light to find it, and only a low ring close by, so it does not colour the whole view.
                float high = Near(here, stops[i].transform.position, 24f) ? 0.02f : 1f;
                if (stops[i].transform.localScale.y != high) stops[i].transform.localScale = new Vector3(1f, high, 1f);
            }
        }

        static void Show(Renderer light, bool show) { if (light.gameObject.activeSelf != show) light.gameObject.SetActive(show); }

        /// <summary>Close on the map, and not on a bridge over it.</summary>
        internal static bool Near(Vector3 a, Vector3 b, float reach) => Mathf.Abs(a.y - b.y) < (reach > 50f ? 60f : 3f) && (a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z) < reach * reach;
    }
}
