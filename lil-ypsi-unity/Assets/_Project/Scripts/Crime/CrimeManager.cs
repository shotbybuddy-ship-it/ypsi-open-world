using System;
using LilYpsi.Core;
using LilYpsi.Player;
using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// Robbing houses in the game: walk up to a marked door, hold E to pick the lock (Jump forces it), and
    /// take the cash and hot goods. A fence buys the goods. The rules are in Burglaries.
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
        [SerializeField] AudioSource alarm;
        [Tooltip("The light at a door and at a fence. Copied for each.")]
        [SerializeField] Renderer doorLight, stopLight;
        [SerializeField] Color doorColour = new(1f, 0.62f, 0.1f), fenceColour = new(0.25f, 0.9f, 0.5f), cutColour = new(1f, 0.3f, 0.3f);

        const float DoorReach = 2.8f, DoorKeep = 3.6f, LightFrom = 140f, StopLightFrom = 260f, AlarmFor = 22f;
        public const float StopReach = 7f;
        static readonly int Colour = Shader.PropertyToID("_Color");

        GetInAndOut.Offer rob, sell;
        Renderer[] doors, stops;
        float alarmUntil;
        bool saw, caught;

        public Burglaries Heist { get; private set; }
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
                alarmUntil = Time.time + AlarmFor;
                alarm.transform.position = city.houses[house].door + Vector3.up * 2.5f;
                wanted.Offend(Offence.HouseAlarm, city.houses[house].door);
                AlarmTripped?.Invoke();
            };
            Heist.Done += Take;
            Heist.GaveUp += () => { if (!jail.Arriving && !caught) Said?.Invoke("You left the door. Hold E until the lock opens.", false); };
            rob = new GetInAndOut.Offer { word = "Rob", order = 2, accept = Begin };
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

        void Begin()
        {
            if (AtDoor < 0 || !Heist.Begin(AtDoor, city.houses[AtDoor].toughness)) return;
            saw = false;
            wanted.OffDuty();
        }

        void Take(Haul haul)
        {
            wallet.Earn(haul.cash);
            Said?.Invoke($"${haul.cash} cash and hot goods worth ${haul.goods}. Find a fence!", true);
            Vector3 door = city.houses[haul.house].door;
            if (haul.alarmed) wanted.Offend(Offence.AlarmedBurglary, door);
            else
            {
                // Every robbery brings the police. Without an alarm they only hear of it once the thief is done.
                wanted.Offend(saw ? Offence.BurglarySeen : Offence.Burglary, door);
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
            Heist.Stop();
            caught = false;
            alarmUntil = 0f;
            return Heist.TakeGoods();
        }

        void Update()
        {
            bool run = wanted.Running && jail.State != Custody.Jailed && !jail.Arriving;
            Vector3 here = player.Current.position;
            ShowLights(here, run);
            bool ring = AlarmRinging && wanted.Running;
            if (alarm.isPlaying != ring) { if (ring) alarm.Play(); else alarm.Pause(); }
            if (!run)
            {
                // A pause in the middle of the lock is no reason to start again, unless the player was taken away.
                (AtDoor, AtFence) = (-1, -1);
                player.Offers(this, null);
                return;
            }
            if (Heist.Busy)
            {
                AtDoor = Near(here, city.houses[Heist.Target].door, DoorKeep) && player.Walking ? Heist.Target : -1;
                saw |= dispatch.InSight;
                Heist.Tick(Time.deltaTime, AtDoor >= 0 && Controls.Use.IsPressed(), Controls.Jump.WasPressedThisFrame());
            }
            else
            {
                AtDoor = player.Walking ? Array.FindIndex(city.houses, h => Near(here, h.door, DoorReach)) : -1;
                Heist.Tick(Time.deltaTime, false, false);
            }
            AtFence = Array.FindIndex(city.fences, f => Near(here, f.road, StopReach) || Near(here, f.curb, 3f));
            player.Offers(this, OfferNow());
        }

        GetInAndOut.Offer OfferNow()
        {
            if (Heist.Busy)
            {
                rob.words = Heist.Rushing ? "Forcing the door..." : "Hold E   (Jump forces the door, but it is loud)";
                return rob;
            }
            if (AtDoor >= 0)
            {
                bool open = Heist.IsOpen(AtDoor);
                rob.words = open ? $"Hold E  Rob this house   ({city.houses[AtDoor].toughness})" : $"This house was just robbed. Try again in {Mathf.CeilToInt(Heist.WaitFor(AtDoor) / 60f)} min";
                rob.accept = open ? Begin : null;
                return rob;
            }
            if (AtFence < 0) return null;
            bool watched = dispatch.InSight && wanted.Stars > 0;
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
